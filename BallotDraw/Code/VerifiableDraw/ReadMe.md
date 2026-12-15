# Verifiable draw

Code for the proposed publicly verifiable ballot draw. See the proposal in [`BallotDraw/ReadMe.md`](../../ReadMe.md).

## Status

Started from an exact copy of the VEC's 2022 code in [`../VEC_2022/`](../VEC_2022/), and being changed step by step towards a verifiable draw.

### Changes so far

1. **`GenerateRandomPositions` takes a seed.** It's now `GenerateRandomPositions(int count, byte[] seed)`. All its random numbers come from the seed, so the same count and seed always give the same result. The shuffle itself is unchanged. The seeded random number stream is in its own file, `SeededRandom.cs`, so `BallotDrawHelper.cs` stays as close to the VEC's original as possible: it differs by three lines (the new `seed` parameter, creating the `SeededRandom`, and calling it in place of `RandomNumberGenerator`). Run `diff ../VEC_2022/BallotDrawHelper.cs BallotDrawHelper.cs` to see them.
2. **A full draw from an input file.** The program reads the candidate lists for every seat from a YAML input file, gives each seat its own seed made from one shared seed, draws every seat, and writes the result to a YAML output file.
3. **Input checks, before and after the seed.** The `check` command checks an input file thoroughly before the seed is known and prints its SHA-256 for publishing. The `draw` command runs exactly the same checks again, and can refuse any file but the published one. See [Checking the input file](#checking-the-input-file).
4. **Seed sources: the NIST Randomness Beacon, Bitcoin, drand and Ethereum.** The input file names the public random sources (a time for NIST, drand and Ethereum, a block height for Bitcoin). `draw` gets and checks each value, combines them into the shared seed, and records every value and the evidence for it in the output file. A source with no valid value within its window is left out. See [Seed sources](#seed-sources).

5. **Council regions drawn as the VEC draws them.** A region's draw is of its groups (the columns above the line), then, separately, of its ungrouped candidates. Version 1 of the method wrongly drew each region as one list of individual candidates. This is version 2, labelled `VerifiableDraw v2`. The input file now lists each region's groups, with their candidates in the order each group lodged them.

6. **Verifying a published result.** The `verify` command checks a published output file against its input file without any seed source's website: the evidence for every value, the shared seed, and every ballot. See [Verifying a result](#verifying-a-result).

## What the program must do

Take two inputs:

1. **The candidate lists** for an election, in a fixed, published format. See [Input file](#input-file).
2. **The seed**, a public random value taken from the sources named in advance. See [`SeedSources.md`](../../SeedSources.md).

From these, produce the ballot order. It must:

- **Give the same result for the same inputs.** Anyone who runs it, on any machine, gets the identical order.
- **Be unbiased.** Every order is equally likely, given a random seed.
- **Be simple and open.** Short enough for parties, candidates and the public to read and check for themselves.
- **Handle every election in one run.** All 96 elections (88 districts and 8 regions) from one seed, with each draw getting its own independent order.
- **Draw regions as the VEC does.** A district's draw orders its candidates. A region's draw is in two parts: the order of the groups above the line, then the order of any ungrouped candidates, who come after every group. [8] A group's own candidates keep the order the group lodged them in: that isn't drawn.

## Usage

You need the .NET SDK first: see [`Setup/`](../../Setup/). Then:

```bash
cd BallotDraw/Code/VerifiableDraw
dotnet run -- check INPUT.yaml
dotnet run -- draw INPUT.yaml [OUTPUT.yaml] [--seed HEX] [--input-sha256 HEX]
dotnet run -- verify INPUT.yaml OUTPUT.yaml [--input-sha256 HEX]
```

- `check`: checks the input file before the seed is known. It lists every problem it finds, with line numbers, or prints the file's SHA-256 if there are none.
- `draw`: checks the input file again, gets the shared seed, then draws every seat.
  - `INPUT.yaml`: the candidate lists, and the seed sources. See [Input file](#input-file).
  - `OUTPUT.yaml`: where to write the result. If left out, the result is printed.
  - `--seed HEX`: gives the shared seed directly, as exactly 64 hexadecimal digits in any case (32 bytes, the size of the SHA-256 hash that combines the seed sources; a short seed such as `00` is refused, since it could be guessed), instead of getting it from the seed sources in the input file. For tests and re-runs. The output then has no sources or evidence.
  - `--input-sha256 HEX`: the SHA-256 published for the input file. If given, the draw refuses any other file.
- `verify`: checks a published output file against its input file, without any seed source's website. See [Verifying a result](#verifying-a-result).

- `seed nist TIME`: gets and checks the NIST Randomness Beacon's value for a time. See [Seed sources](#seed-sources).
- `seed bitcoin HEIGHT`: gets and checks the hash of Bitcoin block HEIGHT. See [Seed sources](#seed-sources).
- `seed drand TIME`: gets and checks the drand round for a time. See [Seed sources](#seed-sources).
- `seed ethereum TIME`: gets and checks Ethereum's RANDAO value for a time. See [Seed sources](#seed-sources).

All exit with code 0 on success and 1 on any problem.

For example, with the 2026 candidates and a test seed:

```bash
dotnet run -- check ../../Data/Candidates/candidates_2026.yaml
SEED=$(printf 'test seed' | sha256sum | cut -d' ' -f1)
dotnet run -- draw ../../Data/Candidates/candidates_2026.yaml result.yaml --seed $SEED \
    --input-sha256 f1e145196c26d9b9dc71bc07ff910d9a264bfd578600a290647436c324b76042
```

Run it again with the same input and seed and you get exactly the same file.

## Checking the input file

Who controls the input file could control the result. A seat's seed fixes the shuffle, but which candidate gets which position depends on their order in the file. Anyone who could change the file after seeing the seed could reorder candidates to put someone first. So the file must be fixed, and published, before the seed exists:

| Step | Who | What |
| --- | --- | --- |
| 1 | VEC | Nominations close. The VEC makes the input file. |
| 2 | VEC | `check` the file. Fix any problems until it passes. |
| 3 | VEC | Publish the file and its SHA-256, before the seed is known. |
| 4 | Parties and the public | `check` the file themselves, and check their own candidates' names. There's time to object. |
| 5 | | The seed becomes known. |
| 6 | Anyone | `draw` with `--input-sha256` set to the published SHA-256. It runs the same checks again, refuses any file but the published one, and draws. |
| 7 | Anyone, at any time | `verify` the published output against the published input. See [Verifying a result](#verifying-a-result). |

`check` and `draw` use the same code for the checks (`InputCheck.cs`), so a file that passes one passes the other. The published SHA-256 fixes every byte of the file: no candidate can be moved and no name changed once the seed is known.

The program can't tell whether a name is spelt correctly: "SMTIH, John" passes. That's why the file is published before the seed: so the people who know the names can check them.

### What is checked

Errors stop the draw. All of them are reported at once, with line and column numbers.

- **The file:** UTF-8, with no byte order mark and `\n` line endings only, so the same content always has the same SHA-256. One YAML document. No YAML anchors, aliases or tags.
- **Keys:** only known keys, written plainly, so misspellings are caught:
  - at the top: `year`, `source`, `assembly` and `council`, with at least one of `assembly` and `council`
  - for each district: `candidates` (required) and `note`
  - for each region: `groups`, `ungrouped` (at least one of them) and `note`
  - for each group: `name` and `candidates` (both required)
  - for each candidate: `name` (required) and `party`
- **Values:** every seat name, group name, candidate name, party, note and source is text in double quotes. This stops YAML reading `~`, `null` or an empty value as "nothing", or `NO` as "false". The one exception is a group without a name, which has `name:` with nothing after it. That's the only way to write it: `name: ~`, `name: null` and `name: ""` are errors, so the file has one form. `year` is a four-digit number.
- **Tidy text:** no empty text, no spaces at the start or end, no two spaces in a row, no tabs, line breaks or unusual spaces, and Unicode in normal form C (NFC), so text that looks the same is stored the same.
- **Seats:** each house lists at least one seat, and each seat at least one candidate. A region's `groups` and `ungrouped`, when given, each list at least one, and each group has at least one candidate. Seat names end in " District" under `assembly` and " Region" under `council`. No seat is listed twice.
- **Order:** a district's candidates, and a region's ungrouped candidates, are in the [candidate order](#candidate-order). A region's groups are in the [group order](#group-order). A group's own candidates are in the order the group lodged them, which isn't checked. The program doesn't sort anything itself: the published file must be exactly what's drawn.
- **Duplicates:** no candidate is listed twice in a seat, whether in a group or ungrouped, and no group name is used twice in a region. The same name may appear more than once only with different parties. That's allowed, but reported as a note for a person to check.

There's deliberately no rule about how many seats a file has: a by-election has just one. `check` prints the number of seats and candidates in each house, for people to compare with what they expect.

### Candidate order

Within each seat, candidates must be listed in this order. It's part of the method, so any other implementation must follow it exactly. Two candidates are compared by, in turn:

1. the sort key of their names
2. their names exactly as written
3. the sort key of their parties (no party counts as empty text, so it comes first)
4. their parties exactly as written

The first of these that differs decides. Text is compared by Unicode code point.

The **sort key** of a piece of text is made by decomposing it (Unicode NFKD), removing every non-spacing mark (Unicode general category Mn), and lowercasing every character (Unicode simple lowercase mapping). So case and accents don't matter: "McLEAN" sorts as "mclean", "DOLEJŠÍ" as "dolejsi", and "de BONO" comes before "DOLAN".

The code is in `CandidateOrder.cs`. The candidate files in [`Data/Candidates/`](../../Data/Candidates/) are built with the same code.

## Verifying a result

```bash
dotnet run -- verify INPUT.yaml OUTPUT.yaml [--input-sha256 HEX]
```

`verify` checks a published result without any seed source's website. Anyone can run it, at any time, even after a source's website has gone. It:

1. checks the input file, as `check` does, and that its SHA-256 is the one the output records (and the published one, if `--input-sha256` is given)
2. checks each seed source's value from the evidence in the output alone:
   - **NIST:** runs the draw's own NIST code against the pulses and certificates in the evidence, as if they were NIST's website. So the same rules decide again which pulse is used, which are skipped as invalid, or whether NIST is left out. Each pulse must link to the one before it, so the evidence can't leave a pulse out in between. The output values, the chain and NIST's signatures are checked, and the certificate is checked against this computer's trusted certificate authorities.
   - **Bitcoin:** the headers of the block before, the block and the 2 on top: their hashes, links and proof of work.
   - **drand:** that the round is the first at or after the time, the League of Entropy's signature on it, and that the randomness is the SHA-256 of the signature.
   - **Ethereum:** that the block is the first at or after the time, and the three headers' hashes and links. The value is the next block's prevRandao.
3. checks that each source's written value is the one its evidence gives
4. combines the values into the shared seed, draws every seat again, and writes the whole output file again. The result must be the published file, byte for byte.

It prints what it checked, then what the evidence can't show, which anyone can look up:

- that the Bitcoin block is still in Bitcoin's main chain (any block explorer shows its hash)
- that the Ethereum block was finalized (any Ethereum block explorer shows it)
- when NIST is left out with no pulse after its window in the evidence, that NIST published nothing more (NIST's beacon shows what it published)
- for an output drawn with `--seed`, where the seed came from

An output drawn with `--seed` from an input file that names seed sources isn't the draw the input file sets out, so it fails. A different method label fails too: check the output with the version of the program that made it.

The last line is `Verified.`, with exit code 0, or `NOT VERIFIED:` and the reason, with exit code 1.

## Seed sources

The shared seed comes from public random values that nobody can know before a stated time. The sources are compared in [`SeedSources.md`](../../SeedSources.md). Each source the program can fetch has its own command.

### Naming the sources in the input file

The input file's `seed` section names each source:

```yaml
year: 2026
source: "..."
seed:
  - type: "nist"
    time: "2026-11-09T12:30:00+11:00"
  - type: "bitcoin"
    height: 980200
  - type: "drand"
    time: "2026-11-09T12:30:00+11:00"
  - type: "ethereum"
    time: "2026-11-09T12:30:00+11:00"
assembly:
  ...
```

- `type`: `"nist"`, `"bitcoin"`, `"drand"` or `"ethereum"`.
- For NIST:
  - `time`: ISO 8601 with a time zone (`Z` or an offset such as `+11:00`).
  - `window_minutes`: optional, from 1 to 1440. The default is 15.
- For Bitcoin:
  - `height`: the number of a block that hasn't been mined yet when the file's SHA-256 is published. The current height plus about 3 leaves a margin for the minutes it takes to publish.
  - No time and no window (see below).
- For drand and Ethereum:
  - `time`: as for NIST.
  - No window (see below).

The input file is published, with its SHA-256, before any of the values exist. So the sources are fixed in advance, and nobody can switch to a source after seeing what it gave. The same source can't be listed twice.

`check` lists the sources, and warns about a value that may already be public: a NIST, drand or Ethereum time that has already passed, or a Bitcoin block that has already been mined. The Bitcoin warning needs the internet to find the current height; offline, it's left out. These are only warnings: a published file keeps passing `check` whenever anyone runs it. To confirm the values were unknown when the file was fixed, compare when its SHA-256 was published with the sources' times and with when the Bitcoin block was mined.

### The window: when a NIST source is left out

NIST gives the first valid pulse at or after its time. If it has no valid pulse by the end of its window (its time plus `window_minutes`), it's left out, and the seed is made from the others. At least one source must give a value, or there's no draw.

Whether NIST is left out depends only on what NIST has published, so anyone checking later gets the same answer. If NIST can't be reached, or might still publish a pulse in the window, `draw` stops with "Can't draw yet" and must be run again later. It never leaves a source out just because it couldn't be reached. Otherwise someone could block a website to steer the result.

Invalid pulses in the window (a wrong output value or a bad signature) are skipped, with the reason recorded. NIST's 2026 certificate problem (below) is the kind of thing this covers.

**Bitcoin has no window.** Block *N* always comes, so Bitcoin can't fail to give a value. And the only record of when a block was mined is its time stamp, which its miner sets. A rule such as "leave Bitcoin out if block *N* isn't mined by time *D*" would let the miner of block *N* look at its hash and, if they didn't like it, stamp the block after *D*, at no cost. So the draw simply waits for block *N* and the blocks on top of it.

**drand and Ethereum have no window either.** Each round or block for a time comes eventually, and its value can't change by coming late: a drand round has only one valid signature, and Ethereum block times are fixed by the protocol, not chosen. So the draw waits for them too.

### Combining the sources

The shared seed is the SHA-256 of this text, as UTF-8, with the lines joined by `\n` and no newline at the end:

```
VerifiableDraw seed v1
nist <time as written in the file> <window in minutes> <value, or none if left out>
bitcoin <block height> <block hash>
drand <time as written in the file> <randomness>
ethereum <time as written in the file> <RANDAO value>
...one line per source, in the file's order
```

For example:

```
VerifiableDraw seed v1
nist 2026-12-14T20:41:30+11:00 15 4811afff...ead84
bitcoin 980062 00000000000000000001ac89...237243
```

Hashing rather than XOR means values of different lengths combine cleanly, a value listed twice doesn't cancel out, and nobody revealing a value last can set the result to a chosen value. The seed is unpredictable as long as any one source used is. Anyone can check it with a standard tool, for example:

```bash
printf 'VerifiableDraw seed v1\nnist 2026-12-14T20:41:30+11:00 15 4811...' | sha256sum
```

### NIST Randomness Beacon

```bash
dotnet run -- seed nist 2026-11-09T14:00:00+11:00
```

```
NIST Randomness Beacon: the first pulse at or after 2026-11-09T03:00:00Z
  Pulse:      https://beacon.nist.gov/beacon/2.0/chain/2/pulse/...
  Time stamp: 2026-11-09T03:00:00.000Z
  Previous:   ...
  Checked:    first at or after the time, output value, link to the previous pulse,
              certificate (engine.beacon.nist.gov, trusted), NIST's signature
Value: <128 hexadecimal digits>
```

NIST publishes a "pulse" about once a minute, each with a 512-bit random output value. [2]

- **Which pulse:** the first pulse whose time stamp is at or after the given time. So nobody, NIST included, could know the value before that time. The time must include a time zone (`Z` or an offset such as `+11:00`), so it means the same moment on every computer.
- **The value:** the pulse's `outputValue`, as 128 lowercase hexadecimal digits.

Before giving the value, the program checks, and refuses the pulse if any check fails:

1. **It's the first pulse at or after the time.** The pulse's time stamp is at or after the time, and the pulse before it is before the time. (Pulses are usually a minute apart, but there are sometimes gaps, so this is checked, not assumed.)
2. **It links to the pulse before it.** Each pulse records the previous pulse's output value, so they form a chain that can't be changed later without detection.
3. **Its output value is right.** The output value is the SHA-512 of the pulse's other fields (in NIST's byte format) followed by its signature. The program recalculates it.
4. **The certificate is NIST's.** The pulse names its certificate by the certificate's SHA-512. The certificate must match it, belong to `engine.beacon.nist.gov` at the National Institute of Standards and Technology, and chain to a certificate authority this computer trusts, as at the pulse's time.
5. **NIST's signature is valid.** The pulse is signed with RSA and SHA-512.

Known limitation: NIST says pulses 1925734 to 1996050 on chain 2 (3 September to 23 October 2026) name the wrong certificate. [3] Those pulses fail the signature check, so they can't be used. Later pulses aren't affected.

### Bitcoin block hash

```bash
dotnet run -- seed bitcoin 980062
```

```
Bitcoin: block 980062
  Block time: 2026-12-14T00:39:52Z (set by the miner)
  Checked:    4 headers' hashes, links and proof of work, 2 blocks on top,
              same blocks from blockstream.info and mempool.space
Value: 00000000000000000001ac89b413695edaf77578e568307c08bdb833ac237243
```

A new Bitcoin block comes about every 10 minutes, at no fixed time. Its hash can't be known before the block is mined. [4]

- **Which block:** a fixed block number (height), named in the input file before the block exists. Bonneau, Clark and Goldfeder analysed exactly this. [4]
- **Why not a time:** each miner sets its block's time stamp, within limits: later than the median of the previous 11 blocks, and no more than 2 hours ahead. [5] So with any rule based on time, such as "the last block before noon" or "the first block after noon", the miner who finds a block near the cut-off could choose, by its time stamp, whether their block is the one used. That costs them nothing. With a fixed height, the only way to influence the value is to throw away a valid block at that height and give up its reward (3.125 bitcoin plus fees), and the replacement is just as random.
- **When it arrives:** not at a set time. A block 3 ahead typically comes in about 30 minutes, but occasionally takes more than an hour.
- **Settled:** the value is used once 2 more blocks are on top of block *N* (about another 20 minutes). Before that, the draw waits.
- **The value:** the block's hash, as 64 lowercase hexadecimal digits, as usually shown. The first 18 or so digits are always zero (that's the proof of work), which leaves about 180 unpredictable bits. That's plenty for a seed, since the shared seed is hashed anyway.

**Chain reorganisations.** Now and then two miners find a block at about the same time, and the network later drops one of them, replacing the newest block. Deeper replacements are very rare: the big ones in Bitcoin's history came from software faults, not attacks. Waiting for 2 blocks on top covers the usual case. The value is the hash of block *N* in the chain as it stands then, with both providers agreeing, and the headers are recorded in the output file. If a deeper reorganisation ever replaced block *N* afterwards, the draw would stand, and the evidence would show exactly what the chain was when it was made. A fixed height is the least affected rule: a reorganisation can change the block at height *N*, but not which height is used.

The program gets the blocks from two public providers run by different organisations, blockstream.info and mempool.space, and checks, refusing the block if any check fails:

1. **Every header is real.** For the block before it, the block, and the 2 on top of it, each header must hash to the hash given for it, link to the header before it, and meet its proof-of-work target. The target must be realistic (no easier than a quarter of block 900000's, from June 2025), and may change only where Bitcoin allows it (every 2016 blocks, by at most 4 times). Faking even one such header would cost about as much as mining a real block.
2. **It's settled.** Both providers have 2 blocks on top of it.
3. **Both providers agree.** The second provider gives the same hash for every one of these blocks.

The program doesn't check the whole chain back to Bitcoin's first block, which would need a full Bitcoin node. The two independent providers and the proof-of-work checks take the place of that. Anyone with a Bitcoin node can check the block hash directly.

### drand

```bash
dotnet run -- seed drand 2026-12-14T11:00:00+11:00
```

```
drand (quicknet): the first round at or after 2026-12-14T00:00:00Z
  Round:   34801012, at 2026-12-14T00:00:00Z
  Relay:   api.drand.sh
  Checked: the League of Entropy's signature on the round, and randomness = SHA-256(signature)
Value: dabd2c1536ab5ad28df47ab24c139eb5eaad64de4b4bff2e1a4fd5620c7868f6
```

drand is run by the League of Entropy, a group of independent organisations (universities, companies and foundations in several countries). Its "quicknet" chain gives a value every 3 seconds. Each value is a threshold BLS signature on the round number: a set number of the members must cooperate to make it, so no one member can know it early or choose it. [6]

- **Which round:** the first round whose time is at or after the given time. Rounds come at fixed times (every 3 seconds from the chain's start, 23 August 2023, 15:09:27 UTC), so the round number follows from the time alone.
- **The value:** the round's `randomness`, the SHA-256 of its signature, as 64 lowercase hexadecimal digits.
- **No choice, even by delay:** BLS signatures are unique: for a given round and key, only one signature is valid. If the network stalled, the round would still have the same value when it resumed.

Before giving the value, the program checks, refusing the round if either check fails:

1. **The group's signature is valid for the round.** The quicknet group's public key, chain hash and timing are fixed in the program, from drand's published chain information. The check uses blst, the widely used BLS library, through the `Nethermind.Crypto.Bls` package.
2. **The randomness is the SHA-256 of the signature.**

So the relay that serves the round doesn't need to be trusted: a wrong value can't pass. The program tries several public relays (api.drand.sh, drand.cloudflare.com, api2.drand.sh) in turn.

### Ethereum

```bash
dotnet run -- seed ethereum 2026-12-14T11:00:00+11:00
```

```
Ethereum: the RANDAO value after the first block at or after 2026-12-14T00:00:00Z
  Block:   26624787, at 2026-12-14T00:00:11Z (the block before: 2026-12-13T23:59:59Z)
  Value from block 26624788 (its prevRandao), finalized
  Checked: 3 headers' hashes and links, finalized, same blocks from ethereum-rpc.publicnode.com and eth-pokt.nodies.app
Value: f498137e5af2b4cd2c21d18a8bce1b7f299178a7c5835f895fc9b6e4c5017b50
```

Ethereum keeps a running random value, the RANDAO mix. Each block's proposer adds their contribution: a signature they can't choose. Each block records the mix as it stood before it, in a header field called `prevRandao`. [7]

- **Which block:** the first block whose time is at or after the given time. Ethereum has a slot every 12 seconds at fixed times, and a block's time is its slot's time. So, unlike Bitcoin's, block times can't be chosen by whoever makes the block.
- **The value:** the RANDAO mix just after that block, which includes its proposer's contribution. It's recorded in the next block's `prevRandao`, and is given as 64 lowercase hexadecimal digits.
- **Settled:** the value is used only once the next block is *finalized*. Ethereum's validators have then committed to it, and replacing it would cost at least a third of all staked ether. Finality takes about 13 to 15 minutes. Before that, the draw waits.
- **Known weakness:** a block's proposer can work out the new mix a few seconds before publishing. They could then choose not to publish, giving up the block's reward, and the value would come from the next block instead. That's a choice between two values, at a cost, and only for whoever happens to propose that one block. [7] It's the same kind of choice a Bitcoin miner has. Combining several sources makes it pointless, since the seed is unpredictable as long as any one source is.

The program gets the blocks from two public providers run by different organisations, ethereum-rpc.publicnode.com and eth-pokt.nodies.app, and checks, refusing the value if any check fails:

1. **Every header is real.** For the block before, the block, and the next block, every header field is recorded, and each header must hash to its block hash (Keccak-256 of the RLP-encoded fields, as Ethereum defines it). They must link in a chain.
2. **It's the first block at or after the time.** The block's time is at or after the time, and the block before it is before the time.
3. **It's final.** Both providers have finalized the next block.
4. **Both providers agree.** The second provider gives the same hash for all three blocks.

The program doesn't check validators' signatures, which would need an Ethereum node. The two independent providers take the place of that. Anyone with an Ethereum node can check the blocks directly.

If Ethereum changes its block format in a future upgrade, the program refuses blocks with fields it doesn't know, rather than guessing, and needs updating.

### Random UChile

Random UChile, the University of Chile's randomness beacon, follows the same standard as NIST's. It isn't supported yet: in December 2026 its service returned only server errors.

### Group order

Within each region, groups must be listed in this order. Like the candidate order, it's part of the method. Groups with a name come first, ordered by the sort key of their names, then by their names exactly as written. Then come groups without a name, ordered by their first candidate, in the candidate order.

A group's name is the name printed above its column, such as "Liberal / The Nationals". A group without one (for example, a group of independents) has `name:` with nothing after it.

**Group voting tickets aren't recorded.** Up to and including the 2022 election, a group in a region could lodge voting tickets: preference orders that were applied to votes cast for the group above the line. The *Electoral Amendment (Miscellaneous Matters) Act 2026* (No. 28 of 2026; passed on 11 August 2026, royal assent on 18 August 2026) removed group voting tickets from Legislative Council elections. Instead, voters number at least 5 boxes, either above or below the line. [10] So the 2026 state election had none: the VEC's 2026 nominations pages say "There are no group voting tickets in the 2026 state election." [9] Tickets never affected the draw, which orders only the groups' columns, so the input file has no place for them. If the law changes back and the draw needs them, the format can be extended once there's a real example to work from.

## How the draw works

The method is simple enough to rebuild in any language from this description.

### 1. A seed for each seat

Each seat's seed is the SHA-256 of four lines of UTF-8 text, joined by `\n`, with no newline at the end:

```
VerifiableDraw v2
<the shared seed, as lowercase hex>
<the house: Assembly or Council>
<the seat name, exactly as in the input file>
```

So every seat gets its own independent draw from the one shared seed, and anyone can check a seat's seed with a standard tool, without this program:

```bash
printf 'VerifiableDraw v2\n<shared seed>\nAssembly\nAlbert Park District' | sha256sum
```

A region has two draws, so it has two seeds, each with a fifth line: `groups` for the order of its groups, and `ungrouped` for the order of its ungrouped candidates.

```bash
printf 'VerifiableDraw v2\n<shared seed>\nCouncil\nEastern Victoria Region\ngroups' | sha256sum
```

The groups are shuffled exactly as a district's candidates are, and the first drawn gets column A, then B, and so on (after Z: AA, AB, ...). The ungrouped candidates are then shuffled with their own seed. A part with nothing in it isn't drawn. A region with one ungrouped candidate still has an `ungrouped` draw, which can only give one answer.

- **The version label** `VerifiableDraw v2` means that if the method ever changes, the label changes too, and so does every seed. Results from different methods can't be confused. Version 1 drew each region as one list of candidates, which was wrong; version 2 draws its groups, then its ungrouped candidates. The new label changes every seed, districts included, so no v1 result can be mistaken for a v2 one.
- **The newlines** keep the parts apart, so there's exactly one way to read the text. A seat name can't contain a newline.
- **The candidate list is deliberately not part of the seed.** The lists are fixed and published before the seed is known (see [Checking the input file](#checking-the-input-file)), so including them would add no protection. And if a list had to be corrected after the draw, only that seat would need re-drawing. The output records the input file's fingerprint, which proves which lists were used.

### 2. A stream of random numbers from the seat's seed

Block *k* of the stream is SHA-256(seat seed followed by *k*), where *k* counts 0, 1, 2 and so on, written as 8 bytes with the most significant byte first. Each 32-byte block is read as eight 32-bit numbers, most significant byte first.

### 3. Each number turned into a choice without bias

To pick from *m* options, take the next number *v*. If *v* is at or above the largest multiple of *m* that is no more than 2^32, throw it away and take the next one. Otherwise, the choice is *v* mod *m*. This makes every option exactly equally likely.

### 4. The shuffle, as the VEC does it

Number the seat's candidates 1 to *n* in the order the input file lists them. Start with the list 1 to *n*. Repeatedly pick one remaining number using step 3, add it to the result and remove it from the list. The first number picked is the candidate at ballot position 1, the second at position 2, and so on.

### Checks

- Known inputs and the results they must give (test vectors) are in [`Tests/`](Tests/).
- A separate version of the whole method, written in Python from this description alone (a one-off check, not kept in this repository), produced output files **byte-identical** to the C# program's for the 2018, 2022 and 2026 candidate lists (96 seats each).
- A seat seed calculated with `printf ... | sha256sum` matched the seed in the program's output.
- Over 60,000 different seeds, all 24 possible orders of 4 candidates came up about equally often (2,422 to 2,600 times each, against an expected 2,500).

### Why not use C#'s built-in `System.Random`?

`System.Random` can be given a seed, but Microsoft doesn't guarantee that the same seed gives the same sequence across major versions of .NET. Its documentation says you shouldn't assume it will. [1] In practice the seeded version has stayed the same so far, but that's a habit, not a promise.

A ballot draw must give the same result for anyone who re-checks it, on any version of .NET or in any other language, possibly years later. So this code uses SHA-256 instead. SHA-256 is a fixed, published standard (FIPS 180-4), it gives the same output everywhere, and it's available in almost every programming language. The rest of the method is a few lines of code in this repository, described above.

[1] Microsoft Learn, [System.Random class](https://learn.microsoft.com/en-us/dotnet/fundamentals/runtime-libraries/system-random).

[2] NIST, [Interoperable Randomness Beacons: Beacon 2.0](https://csrc.nist.gov/projects/interoperable-randomness-beacons/beacon-20), and NISTIR 8213 (draft), *A Reference for Randomness Beacons: Format and Protocol Version 2*.

[3] The notice on NIST's [Beacon 2.0](https://csrc.nist.gov/projects/interoperable-randomness-beacons/beacon-20) page, dated 23 October 2026.

[4] Joseph Bonneau, Jeremy Clark and Steven Goldfeder, ["On Bitcoin as a public randomness source"](https://eprint.iacr.org/2015/1015), Cryptology ePrint Archive 2015/1015.

[5] Bitcoin's developer documentation on [block headers](https://developer.bitcoin.org/reference/block_chain.html#block-headers): a header's time must be later than the median time of the previous 11 blocks, and nodes won't accept one more than two hours in the future.

[6] drand, [documentation](https://docs.drand.love/) and [quicknet chain information](https://api.drand.sh/52db9ba70e0cc0f6eaf7803dd07447a1f5477735fd3f661792ba94600c84e971/info); the League of Entropy, [members](https://www.drand.love/loe).

[7] Ethereum, [EIP-4399: Supplant DIFFICULTY opcode with PREVRANDAO](https://eips.ethereum.org/EIPS/eip-4399), which explains the RANDAO value and the proposer's one-bit choice.

[8] Victorian Electoral Commission, [Become a state election candidate](https://www.vec.vic.gov.au/candidates-and-parties/become-a-state-election-candidate), section "Ballot paper order": "The ballot draw for each region election is drawn randomly in 2 parts: the order of groups above the line; the order of ungrouped candidates." Read 15 December 2026.

[9] Victorian Electoral Commission, nominations page for each region, for example [Eastern Victoria Region](https://www.vec.vic.gov.au/electoral-boundaries/state-regions/eastern-victoria-region/nominations): "There are no group voting tickets in the 2026 state election." Read 15 December 2026.

[10] Parliament of Victoria, [Electoral Amendment (Miscellaneous Matters) Bill 2026](https://www.legislation.vic.gov.au/bills/electoral-amendment-miscellaneous-matters-bill-2026): Legislative Council third reading 11 August 2026, royal assent 18 August 2026, Act number 28/2026. Victorian Electoral Commission, [2026 legislation amendments](https://www.vec.vic.gov.au/about-us/legislation/electoral-act-amendments-2026): "Group voting tickets have been removed from Legislative Council elections" and "Voters will need to number at least 5 boxes in order of preference, either above or below the line." Both read 15 December 2026.

## Input file

The candidate lists, in the YAML format described in [`Data/Candidates/`](../../Data/Candidates/): for each district, the candidates' names and parties, in alphabetical order; for each region, its groups (each with its candidates in lodged order) and its ungrouped candidates. For example:

```yaml
council:
  "Eastern Victoria Region":
    groups:
      - name: "Liberal / The Nationals"
        candidates:
          - name: "HEATH, Renee"
            party: "Liberal Party of Australia - Victorian Division"
          - name: "BATH, Melina"
            party: "National Party of Australia - Victoria"
          ...
      - name:                  # a group without a name
        candidates:
          - name: "PITT, Ant"
          - name: "COXALL, Kate"
    ungrouped:                 # left out when there are none
      - name: "..."
```
 The files there for 2018, 2022 and 2026 are examples. The input doesn't include any ballot order, because that's what the draw produces.

The order of candidates in the input matters. The program numbers them in the order it reads them, so everyone checking a draw must start from the identical file. They must be in the [candidate order](#candidate-order), which makes the list easy to produce and check. The file must pass all the [checks](#what-is-checked).

## Output file

The output gives the ballot order for every seat, and records everything needed to re-run the draw and get the same answer. It's YAML, shaped like the input:

```yaml
# Ballot draw result. Anyone can check it by running the same
# program on the same input file with the same seed.
draw:
  method: "VerifiableDraw v2"
  version: "1.0.0+27f15ecd8142cb4c8d75650119159eb18487cfe3"
  input:
    file: "candidates_2026.yaml"
    sha256: "f1e145196c26d9b9dc71bc07ff910d9a264bfd578600a290647436c324b76042"
  seed:
    combined: "235be5ab8ea6a27a89e1b5c8b98a53eac4a791f3263c173420aba8dea3283363"
assembly:
  "Albert Park District":
    seed: "275a6ffa767fab524abfaefa1e00f0266f08240ae351bec9f78494e63db9c161"
    ballot:
      - position: 1
        name: "BOLGER, Colleen"
        party: "Victorian Socialists"
      - position: 2
        name: "DRAGWIDGE, Georgie"
      - position: 3
        name: "LINDRUM, Tam"
        party: "One Nation Victoria"
      ...
council:
  "Eastern Victoria Region":
    groups:
      seed: "4246b569e8d12a51635fca7a38bc4ef0cedc144039090af74090c0d5644bb124"
      ballot:
        - group: "A"
          name: "Animal Justice Party"
          candidates:
            - name: "JEGES, Helen"
              party: "Animal Justice Party"
            - name: "WATERS, Philip Keith Geoffrey"
              party: "Animal Justice Party"
        ...
  "Northern Metropolitan Region":
    groups:
      ...
    ungrouped:
      seed: "65013e6f998058a7ffc6af320ac26b526811e920f20a7a60cef02e59495b9190"
      ballot:
        - position: 1
          name: "RAZOS, Peter"
```

This is real output, from the 2026 candidate lists with the test seed SHA-256("test seed"). It is not a prediction of any real draw.

### What each part is for

| Part | Why it's there |
| --- | --- |
| `draw.method` | The method label, also used in every seat's seed. |
| `draw.version` | The program's version and the git commit it was built from. A draw can only be re-checked with the same method, and the commit identifies the code permanently. It shows the last commit, so it doesn't reveal uncommitted changes: an official draw must be run from a clean, committed copy. |
| `draw.input.sha256` | The SHA-256 fingerprint of the input file. It proves which candidate lists were used. Changing even one character of the input changes the fingerprint. |
| `draw.seed.combined` | The shared seed. |
| `draw.seed.hashed_text` | The text whose SHA-256 is the shared seed (see [Combining the sources](#combining-the-sources)). Only when the seed came from the sources. |
| `draw.seed.sources` | For each source, in the input file's order: its `type`, and its `time` and `window_minutes` (NIST), `height` (Bitcoin) or `time` (drand, Ethereum), whether it was `used`, and its `value` or the reason it was `left_out`. Then the evidence, below. |
| `draw.seed.sources[].nist` | Every field of each NIST pulse involved, exactly as NIST published it: the `pulse` used, the `previous` pulse (showing it's the first at or after the time), any `skipped` invalid pulses with the reason, the first pulse `after_window` when none was valid, and NIST's `certificates` in PEM form. Enough to check the output value and NIST's signature without NIST. |
| `draw.seed.sources[].bitcoin` | The `block` (height, hash, and the time its miner gave it), the number of `blocks_on_top`, the two `providers`, and every block header used (the block before, the block, and the 2 on top). Enough to check the hashes, links and proof of work without any provider. |
| `draw.seed.sources[].drand` | The quicknet chain's details (chain hash, scheme, public key, start time and period), the `round` and its time, its `signature` and `randomness`, and the `relay` it came from. Enough to check the signature without drand. |
| `draw.seed.sources[].ethereum` | The two `providers`, and for the `previous` block, the `block` and the `next` block: number, hash, time, and every header field. Enough to check the hashes, links and value without any provider. |
| `seed` for each district | The district's own seed, made as described in [How the draw works](#1-a-seed-for-each-seat). |
| `ballot` | The result: candidates in ballot paper order, with their `position` (1 = top). `party` is left out for candidates with no party, as in the input. |
| `groups` for each region | The region's group draw: its `seed` (with the fifth line `groups`) and its `ballot`, the groups in column order. Each has its `group` letter, its `name` (`name:` with nothing after it for a group without one, as in the input) and its `candidates` in the order the group lodged them. Left out if the region has no groups. |
| `ungrouped` for each region | The region's ungrouped draw: its `seed` (with the fifth line `ungrouped`) and its `ballot`, the ungrouped candidates in order, with their `position` among the ungrouped candidates (1 = first, after every group). Left out if the region has none. |


### Rules

- **The output must be identical every time.** The same program, input and seed must produce exactly the same file, byte for byte. So it has:
  - no timestamps or other details of the run
  - seats in the same order as the input file
  - every text value in double quotes, with only `\` and `"` escaped (and any control characters as `\uXXXX`)
  - UTF-8 encoding, with no byte order mark
  - `\n` line endings

  Two people can then compare their results by comparing the SHA-256 fingerprints of their output files.
- **The output never feeds back in.** No draw starts from an output file. To check a draw, `verify` it: that checks the evidence in the output, then draws again from the input file and compares the result with the published file, byte for byte. Or re-run `draw` from the input file (which gets the same values from the sources) and compare the two files. The evidence lets the values be checked even if a source's website is gone.

## Files

| File | What it is |
| --- | --- |
| `Program.cs` | Starts the program. |
| `Cli.cs` | The `check`, `draw`, `verify` and `seed` commands: reads the arguments and the input file, reports problems, and writes the output. |
| `InputCheck.cs` | Reads the input file and runs every check on it. Used by `check`, `draw` and `verify`. |
| `Verify.cs` | Checks a published output file: rebuilds each source's result from its evidence and checks it, then writes the output again and compares it with the published file. |
| `Sources/SharedSeed.cs` | The input file's seed sources, the window rule, combining the values into the shared seed, and writing the evidence into the output. |
| `Sources/NistBeacon.cs` | Gets a NIST Randomness Beacon pulse for a time (or for a window), and checks it. |
| `Sources/BitcoinBlock.cs` | Gets the Bitcoin block at a height from two providers, and checks it. |
| `Sources/Drand.cs` | Gets the drand quicknet round for a time, and checks its BLS signature. |
| `Sources/Ethereum.cs` | Gets the Ethereum RANDAO value for a time from two providers, and checks the block headers. |
| `Sources/Keccak.cs` | Keccak-256 and RLP encoding, which Ethereum uses for block hashes. |
| `CandidateOrder.cs` | The candidate order rule. Also used by `BallotDraw/Data/Candidates/BuildCandidates`. |
| `Draw.cs` | Seat seeds, the ballot order for a seat, and writing the output file. |
| `BallotDrawHelper.cs` | The shuffle (`BallotDrawHelper`), kept as close to the VEC's original as possible. |
| `SeededRandom.cs` | The seeded random number stream (`SeededRandom`): SHA-256 in counter mode, with the bias rule. It also checks that a seed is given. |
| `VerifiableDraw.csproj` | The .NET project file (targets .NET 10, uses the YamlDotNet package to read YAML and Nethermind.Crypto.Bls to check drand's signatures). |
| `Tests/` | The tests and test vectors: a project of its own, left out of the program's build. See [`Tests/ReadMe.md`](Tests/ReadMe.md). |
| `.gitignore` | Keeps build output (`bin/`, `obj/`) out of git. |

## Copyright

`BallotDrawHelper.cs` starts from the VEC's code, so its copyright belongs to its authors and the VEC, as described in [`../VEC_2022/`](../VEC_2022/). Changes made here, and the other files, are covered by this repository's MIT licence.
