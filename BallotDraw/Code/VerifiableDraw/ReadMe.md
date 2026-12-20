# Verifiable draw

Code for the proposed publicly verifiable ballot draw. See the proposal in [`BallotDraw/ReadMe.md`](../../ReadMe.md). The user guides in [`BallotDraw/UserDoc/`](../../UserDoc/) explain the draw for VEC staff and the public; this file explains the program, exactly enough to rebuild it.

## Status

Started from an exact copy of the VEC's 2022 code in [`../VEC_2022/`](../VEC_2022/), and changed step by step towards a verifiable draw. This is version 3 of the method, labelled `VerifiableDraw v3`.

### Changes so far

1. **`GenerateRandomPositions` takes a seed.** It's now `GenerateRandomPositions(int count, byte[] seed)`. All its random numbers come from the seed, so the same count and seed always give the same result. The shuffle itself is unchanged. The seeded random number stream is in its own file, `SeededRandom.cs`, so `BallotDrawHelper.cs` stays as close to the VEC's original as possible: it differs by three lines (the new `seed` parameter, creating the `SeededRandom`, and calling it in place of `RandomNumberGenerator`). Run `diff ../VEC_2022/BallotDrawHelper.cs BallotDrawHelper.cs` to see them.
2. **Seed sources: the NIST Randomness Beacon, Bitcoin, drand and Ethereum.** The draw gets and checks each source's value, combines them into the seed, and records every value and the evidence for it in the draw result. A NIST source with no valid value within its window is left out. See [Seed sources](#seed-sources).
3. **Verifying a published result.** The `verify` command checks a draw result against its published draw file without any seed source's website: the evidence for every value, the seed, and every draw. See [Verifying a draw result](#verifying-a-draw-result).
4. **A public manual draw as a seed source.** Numbers drawn by hand in public, typed in with `--manual`. The VEC decides the form of the draw; the program records it, checks only that the numbers are whole numbers separated by commas, and writes them one way. See [Public manual draw](#public-manual-draw).
5. **Version 3: named draws of free text.** Versions 1 and 2 read a structured file of districts, regions, groups and candidates, and drew each seat from a seed made from its house and name. Version 3 has no electoral structure built in, like the VEC's own code, which shuffles a count: a draw is a name and a list of entries, each a line of text. VEC staff write a forgiving [draw request](#the-draw-request); the program turns it into the [published draw file](#the-published-draw-file), in one exact form, with a draw seed for each draw; after the seed times, the draw makes the [draw result](#the-draw-result). Every file the program makes has its own fingerprint file and records the program's version. The v2 input and output formats, and the code for them, are gone.

## What the program must do

Take two inputs:

1. **The draws** for an election: each a name and a list of entries, fixed and published before the seed exists. See [The published draw file](#the-published-draw-file).
2. **The seed**, made from public random values taken from the sources named in advance. See [`SeedSources.md`](../../SeedSources.md).

From these, put every draw's entries in order. It must:

- **Give the same result for the same inputs.** Anyone who runs it, on any machine, gets the identical order.
- **Be unbiased.** Every order is equally likely, given a random seed.
- **Be simple and open.** Short enough for parties, candidates and the public to read and check for themselves.
- **Handle every draw in one run.** A general election (88 districts, and each region's groups and ungrouped candidates) from one seed, with each draw getting its own independent order. A by-election has one draw.
- **Not interpret the entries.** What a draw is (a district's candidates, a region's groups [8]) and what an entry says is for the VEC to decide; the [style guide](../../UserDoc/03-Style-guide.md) suggests how. To the program, an entry is a line of text.

## Usage

You need the .NET SDK first: see [`Setup/`](../../Setup/). Then:

```bash
cd BallotDraw/Code/VerifiableDraw
dotnet run -- check REQUEST.yaml
dotnet run -- publish REQUEST.yaml [PUBLISHED.draw.yaml]
dotnet run -- draw PUBLISHED.draw.yaml [RESULT.result.yaml] [--fingerprint HEX] [--manual NUMBERS]
dotnet run -- verify PUBLISHED.draw.yaml RESULT.result.yaml [--fingerprint HEX]
```

- `check`: checks a draw request. It lists every problem, with its line and column, or lists what the request sets out: the election, each seed source with its exact time, and every draw with its number of entries, for a person to confirm. It warns about a time that has passed or a Bitcoin block already mined.
- `publish`: checks the draw request as `check` does, then writes the published draw file and its fingerprint file (the name with `.sha256` added). Without a name, the published draw file is named after the request: `nepean-2026.yaml` or `nepean-2026.request.yaml` give `nepean-2026.draw.yaml`, in the same folder.
- `draw`: reads the published draw file (refusing anything but the program's exact form), gets and checks each seed source's value, combines them into the seed, and draws every draw. Writes the draw result and its fingerprint file. Without a name, `nepean-2026.draw.yaml` gives `nepean-2026.result.yaml`. With `--fingerprint`, refuses any published draw file but the one with that fingerprint (64 hexadecimal digits, in any case). If the published draw file names a [public manual draw](#public-manual-draw), `--manual` gives its numbers, separated by commas, such as `--manual "7, 23, 31"`.
- `verify`: checks a draw result against its published draw file, without any seed source's website. See [Verifying a draw result](#verifying-a-draw-result).
- `seed nist TIME`, `seed bitcoin HEIGHT`, `seed drand TIME`, `seed ethereum TIME`: get and check one source's value, for a time (ISO 8601 with a time zone) or a block height. See [Seed sources](#seed-sources).

`publish` and `draw` never replace a file that exists. All exit with code 0 on success and 1 on any problem.

For example, with the [Nepean example](../../UserDoc/Examples/nepean-2026/) (its seed times have passed, so `check` warns about them):

```bash
T=../../UserDoc/Examples/nepean-2026
dotnet run -- check $T/nepean-2026.request.yaml
dotnet run -- publish $T/nepean-2026.request.yaml /tmp/nepean.draw.yaml
dotnet run -- draw /tmp/nepean.draw.yaml /tmp/nepean.result.yaml
dotnet run -- verify $T/nepean-2026.draw.yaml $T/nepean-2026.result.yaml
```

The published draw file and draw result made this way differ from those in the example only in their `version` line, and the draw result in the name of the published draw file (and so in their fingerprints). Every draw's seed and order is the same.

## The process

Who controls the list of entries could control the result. A draw's seed fixes the shuffle, but which entry gets which position depends on the entries. Anyone who could change them after seeing the seed could put someone first. So they must be fixed, and published, before the seed exists:

| Step | Who | What |
| --- | --- | --- |
| 1 | VEC staff | After nominations close, write the draw request. `check` it, and fix any problems until it passes. |
| 2 | VEC staff | `publish` it: the program writes the published draw file and its fingerprint file. |
| 3 | VEC | Publish both, before any seed time. |
| 4 | Parties and the public | Check their own entries, and the fingerprint. There's time to object. |
| 5 | | The seed sources publish their values. |
| 6 | Anyone | `draw` the published draw file, with `--fingerprint` set to the published fingerprint. |
| 7 | Anyone, at any time | `verify` the draw result against the published draw file. |

The published fingerprint fixes every byte of the published draw file: no entry can be changed, added or moved once the seed is known.

The program can't tell whether a name is spelt correctly: "SMTIH, John" passes. That's why the file is published before the seed: so the people who know the names can check them.

## The draw request

The file VEC staff write, described for them in [Writing the draw request](../../UserDoc/02-Writing-the-draw-request.md). It is forgiving about how things are written, and strict about what they mean. For example:

```yaml
election: 2026 Nepean District By-election
prepared_from: VEC Nepean District by-election results page, first preference results
seed:
  nist: 2026-04-10 13:00
  drand: 2026-04-10 13:00
  ethereum: 2026-04-10 13:00
  bitcoin: 944417
draws:
  Nepean District:
    - ANGELICO, Peter (Libertarian)
    - HEALY, Sianan (The Greens)
    ...
  Narracan District:              # a draw with a note
    note: The 2022 election failed after a candidate died. ...
    entries:
      - ABELMAN, Michael (Liberal Democrats)
      ...
```

The code is in `DrawRequest.cs`. All problems are reported at once, each with its line and column.

- **The file:** UTF-8. A byte order mark and Windows line endings are accepted. One YAML document, with no anchors, aliases or tags.
- **Sections:** `election`, `prepared_from`, `seed` and `draws`, all required, in any order. No others.
- **Values:** every value is text, read as written: YAML's other types don't apply, so `NO` is the text "NO". A value must be on one line. A value written without quotes must start with a letter or a digit, so that YAML can't read it as something else (a value starting with `(`, `-`, `*` or `'`, for example, must be in double quotes). Every value is then [tidied](#text-tidying-and-order).
- **Seed sources:** `seed` names at least one of `nist`, `drand`, `ethereum` and `manual` (each with a time) and `bitcoin` (with a block number), each at most once, in any order. `nist_window_minutes` is optional, from 1 to 1440, 15 if left out, and only with `nist`. `manual_form` is required with `manual`, and only with it: any tidy text.
- **Times:** Melbourne local time, `YYYY-MM-DD HH:MM`, 24-hour clock, no time zone. The program converts each to an exact time with its offset from UTC, using **this computer's time zone data** for Melbourne (`Australia/Melbourne`): no daylight saving rules are built into the program. A time that doesn't exist (the hour skipped when the clocks go forward) or happens twice (the hour repeated when they go back) is an error. Whoever publishes checks the converted times, which `check` lists and the published draw file records. Anyone reading the published draw file needs no time zone data.
- **Draws:** at least one. Each has a name and at least one entry, written either as a list under its name, or as `entries:` (a list) and an optional `note:` under its name.
- **Duplicates:** no two draw names, and no two entries in one draw, may have the same [sort key](#text-tidying-and-order): text that differs only in capitals or accents counts as the same, and is an error. This is so the sort key alone decides the order, and nobody can tell two entries apart only by their capitals.

There's deliberately no rule about how many draws or entries there are, or what they say. `check` prints the totals and every draw's name and number of entries, for people to compare with what they expect.

### Text: tidying and order

Both are part of the method, so any other implementation must follow them exactly. The code is in `Text.cs`.

**Tidying.** Spaces at the start and end are removed, and two or more spaces in a row become one. The text is put in Unicode normal form C (NFC), so that text which looks the same is stored the same. A tab, a line break, any other control character, a space character other than the ordinary space, an invisible formatting character (Unicode general category Cf, such as a zero-width space), or an invalid Unicode character is an error, not tidied. Empty text is an error.

**Order.** The seed sources go in the fixed order NIST, Bitcoin, drand, Ethereum, manual. Draws, and the entries in each draw, are ordered by their **sort keys**. The sort key of a piece of text is made by decomposing it (Unicode NFKD), removing every non-spacing mark (Unicode general category Mn), and lowercasing every character (Unicode simple lowercase mapping). Sort keys are compared by Unicode code point, and the first difference decides; if one is the start of the other, the shorter comes first. So case and accents don't matter: "McLEAN" sorts as "mclean", "DOLEJŠÍ" as "dolejsi", and "de BONO" comes before "DOLAN". Since no two can share a sort key, nothing else is needed. Guide 04, section 5.1, gives examples.

**Unicode versions.** .NET takes its Unicode data from the operating system's Unicode library, which may differ between versions of Windows, Linux and macOS. For the letters, accents and punctuation in names, every current system gives the same results. A character added in a very recent version of Unicode could be decomposed or lowercased differently on an older system. This only matters if an entry uses such a character; a published draw file is checked on whatever computer reads it (below), so any difference would show.

### Regions and groups

To the program, a region is just draws named by the VEC: the [style guide](../../UserDoc/03-Style-guide.md) suggests two, `<region>, groups` and `<region>, ungrouped candidates`, since the VEC draws a region in two parts. [8]

**Group voting tickets aren't recorded.** Up to and including the 2022 election, a group in a region could lodge voting tickets: preference orders that were applied to votes cast for the group above the line. The *Electoral Amendment (Miscellaneous Matters) Act 2026* (No. 28 of 2026; passed on 11 August 2026, royal assent on 18 August 2026) removed group voting tickets from Legislative Council elections. Instead, voters number at least 5 boxes, either above or below the line. [10] So the 2026 state election had none: the VEC's 2026 nominations pages say "There are no group voting tickets in the 2026 state election." [9] Tickets never affected the draw, which orders only the groups' columns.

## The published draw file

The exact, final statement of the draws, made by `publish` and described for readers in [The published draw file](../../UserDoc/04-The-published-draw-file.md). For example, from the [Nepean example](../../UserDoc/Examples/nepean-2026/):

```yaml
# Published draw file, made by the draw program from a draw request.
# Don't edit it: any change gives a different fingerprint.
method: "VerifiableDraw v3"
version: "3.0.0+0123456789abcdef0123456789abcdef01234567"
election: "2026 Nepean District By-election"
prepared_from: "VEC Nepean District by-election results page, first preference results"
seed:
  - source: "nist"
    time: "2026-04-10T13:00:00+10:00"
    window_minutes: 15
  - source: "bitcoin"
    height: 944417
  - source: "drand"
    time: "2026-04-10T13:00:00+10:00"
  - source: "ethereum"
    time: "2026-04-10T13:00:00+10:00"
draws:
  "Nepean District":
    draw_seed: "a37da5edc44a5841c4807d08a9f6a82601583d921e083efa54399804ee8136fd"
    entries:
      - "ANGELICO, Peter (Libertarian)"
      ...
```

The code is in `PublishedDrawFile.cs`. It has one exact form:

- the two header lines, then `method`, `version`, `election`, `prepared_from`, `seed` and `draws`, in that order
- the seed sources in the fixed order, each with `source`, then `time` (and `window_minutes` for NIST, always written, or `form` for a manual draw) or `height`
- times as ISO 8601, to the second, with the offset from UTC (`+10:00`, never `Z`)
- the draws in [order](#text-tidying-and-order), each with `draw_seed`, then `note` if it has one, then `entries` in order
- every text value tidy and in double quotes, with only `\` and `"` escaped (and any control character as `\uXXXX`)
- UTF-8 with no byte order mark, and `\n` line endings

The same draw request, with the same version of the program, always gives exactly the same file. `version` is the program's release number and the git commit it was built from (see [the draw result](#the-draw-result)); it doesn't affect the draw.

**Reading it.** `draw` and `verify` accept nothing but this form. The reader checks the method, that every value is tidy, that no two draw names or entries in a draw share a sort key, and that every `draw_seed` is the draw seed of its name. Then it writes the file again from what it read, and requires exactly the same bytes. So a published draw file that the program accepts is exactly what the program writes, and its fingerprint identifies everything in it.

**The fingerprint file** is named after the file with `.sha256` added, and holds the SHA-256 of the file in the form `sha256sum -c` reads: the 64 hexadecimal digits, two spaces, the file's name, and a line break.

## How the draw works

The method is simple enough to rebuild in any language from this description.

### 1. A seed for each draw

Each draw has a **draw seed**: the SHA-256 of two lines of UTF-8 text, joined by `\n`, with no newline at the end:

```
VerifiableDraw v3
<the draw's name, exactly as in the published draw file>
```

It is published in the published draw file, so a name that looks the same but differs in some hidden way (a trailing space, a different dash) shows up as a different draw seed before the draw, not as a different result after it. The draw seed is checked whenever the published draw file is read.

When the seed is known, each **draw's own seed** is the SHA-256 of three lines:

```
VerifiableDraw v3
<the seed, as lowercase hex>
<the draw seed, as lowercase hex>
```

So every draw gets its own independent draw from the one seed, and anyone can check it with a standard tool, without this program:

```bash
printf 'VerifiableDraw v3\nNepean District' | sha256sum
# a37da5edc44a5841c4807d08a9f6a82601583d921e083efa54399804ee8136fd
printf 'VerifiableDraw v3\n4699b123c69407847590700791c1ff886de938872d15594164ed5aafae781dd4\na37da5edc44a5841c4807d08a9f6a82601583d921e083efa54399804ee8136fd' | sha256sum
# d916171bc15fa69950b8c2c9aa921bded684e9c5530f41d72220ea1905e421e5
```

- **The version label** `VerifiableDraw v3` means that if the method ever changes, the label changes too, and so does every seed. Results from different methods can't be confused. Version 1 drew each region as one list of candidates, which was wrong; version 2 drew a region's groups, then its ungrouped candidates, from seeds made from the house and seat name; version 3 draws named lists of text.
- **The newlines** keep the parts apart, so there's exactly one way to read the text. A draw name can't contain a newline.
- **The entries are deliberately not part of any seed.** They are fixed and published before the seed is known, and the fingerprint covers them, so including them would add no protection. A draw seed depends only on the name, so district and region names, known long in advance, have draw seeds that can be worked out and published early.

### 2. A stream of random numbers from the draw's seed

Block *k* of the stream is SHA-256(the draw's seed followed by *k*), where *k* counts 0, 1, 2 and so on, written as 8 bytes with the most significant byte first. Each 32-byte block is read as eight 32-bit numbers, most significant byte first.

### 3. Each number turned into a choice without bias

To pick from *m* options, take the next number *v*. If *v* is at or above the largest multiple of *m* that is no more than 2^32, throw it away and take the next one. Otherwise, the choice is *v* mod *m*. This makes every option exactly equally likely.

### 4. The shuffle, as the VEC does it

Number the draw's entries 1 to *n* in their order in the published draw file (the [text order](#text-tidying-and-order)). Start with the list 1 to *n*. Repeatedly pick one remaining number using step 3, add it to the result and remove it from the list. The first number picked is the entry at position 1, the second at position 2, and so on.

### Checks

- Known inputs and the results they must give are in [`Tests/`](Tests/): among them the Nepean example, drawn from the real seed sources, which `verify` checks offline.
- The Nepean draw seed and the draw's own seed calculated with `printf ... | sha256sum` match the program's (above).
- For version 2, a separate version of the whole method, written from this description alone (a one-off check, not kept in this repository), produced output files byte-identical to the program's for the 2018, 2022 and 2026 candidate lists. That check hasn't been repeated for version 3; steps 2 to 4 are unchanged.
- Over 60,000 different seeds, all 24 possible orders of 4 entries came up about equally often (2,422 to 2,600 times each, against an expected 2,500).

### Why not use C#'s built-in `System.Random`?

`System.Random` can be given a seed, but Microsoft doesn't guarantee that the same seed gives the same sequence across major versions of .NET. Its documentation says you shouldn't assume it will. [1] In practice the seeded version has stayed the same so far, but that's a habit, not a promise.

A ballot draw must give the same result for anyone who re-checks it, on any version of .NET or in any other language, possibly years later. So this code uses SHA-256 instead. SHA-256 is a fixed, published standard (FIPS 180-4), it gives the same output everywhere, and it's available in almost every programming language. The rest of the method is a few lines of code in this repository, described above.

## Seed sources

The seed comes from public random values that nobody can know before a stated time. The sources are compared in [`SeedSources.md`](../../SeedSources.md). Each source the program can fetch has its own command.

### Naming the sources

The draw request names the sources (see [The draw request](#the-draw-request)), and the published draw file records them in exact form:

- **NIST:** a time, and a window in minutes, from 1 to 1440 (15 unless the draw request says otherwise).
- **Bitcoin:** a block height: the number of a block that won't have been mined when the published draw file is published. No time and no window (see below).
- **drand and Ethereum:** a time. No window (see below).
- **Public manual draw:** a time, and the VEC's description of the draw (`form`). No window: the draw can't be run without its numbers.

Each source can be named once. The published draw file is published, with its fingerprint, before any of the values exist. So the sources are fixed in advance, and nobody can switch to a source after seeing what it gave.

`check` and `publish` list the sources, and warn about a value that may already be public: a NIST, drand or Ethereum time that has already passed (not a manual draw's: its timing is for the VEC), or a Bitcoin block that has already been mined. The Bitcoin warning needs the internet to find the current height; offline, it's left out. These are only warnings. To confirm the values were unknown when the file was fixed, compare when its fingerprint was published with the sources' times and with when the Bitcoin block was mined.

### The window: when a NIST source is left out

NIST gives the first valid pulse at or after its time. If it has no valid pulse by the end of its window (its time plus `window_minutes`), it's left out, and the seed is made from the others. At least one source must give a value, or there's no draw.

Whether NIST is left out depends only on what NIST has published, so anyone checking later gets the same answer. If NIST can't be reached, or might still publish a pulse in the window, `draw` stops with "Can't draw yet" and must be run again later. It never leaves a source out just because it couldn't be reached. Otherwise someone could block a website to steer the result.

Invalid pulses in the window (a wrong output value or a bad signature) are skipped, with the reason recorded. NIST's 2026 certificate problem (below) is the kind of thing this covers.

**Bitcoin has no window.** Block *N* always comes, so Bitcoin can't fail to give a value. And the only record of when a block was mined is its time stamp, which its miner sets. A rule such as "leave Bitcoin out if block *N* isn't mined by time *D*" would let the miner of block *N* look at its hash and, if they didn't like it, stamp the block after *D*, at no cost. So the draw simply waits for block *N* and the blocks on top of it.

**drand and Ethereum have no window either.** Each round or block for a time comes eventually, and its value can't change by coming late: a drand round has only one valid signature, and Ethereum block times are fixed by the protocol, not chosen. So the draw waits for them too.

### Combining the sources

The seed is the SHA-256 of this text, as UTF-8, with the lines joined by `\n` and no newline at the end:

```
VerifiableDraw seed v1
nist <time as in the published draw file> <window in minutes> <value, or none if left out>
bitcoin <block height> <block hash>
drand <time as in the published draw file> <randomness>
ethereum <time as in the published draw file> <RANDAO value>
manual <time as in the published draw file> <the numbers drawn, written as below>
...one line per source named, in this order (each source at most once)
```

For example:

```
VerifiableDraw seed v1
nist 2026-04-10T13:00:00+10:00 15 f658ffc9...7c99a5
bitcoin 944417 000000000000000000018675...2793f6
drand 2026-04-10T13:00:00+10:00 68975517...bdf7b6
ethereum 2026-04-10T13:00:00+10:00 5dcece5d...198c2a
```

Hashing rather than XOR means values of different lengths combine cleanly, a value listed twice doesn't cancel out, and nobody revealing a value last can set the result to a chosen value. The seed is unpredictable as long as any one source used is. Anyone can check it with a standard tool, for example:

```bash
printf 'VerifiableDraw seed v1\nnist 2026-04-10T13:00:00+10:00 15 f658...' | sha256sum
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
4. **The certificate is NIST's.** The pulse names its certificate by the certificate's SHA-512. The certificate must match it, belong to `engine.beacon.nist.gov` at the National Institute of Standards and Technology, and chain to a certificate authority this computer trusts, as at the pulse's time. The draw records the whole chain, up to and including the root, in the evidence, so `verify` can check it later without depending on which roots are still trusted. (A root that was trusted in 2022, DigiCert Global Root CA, is no longer in some systems' trusted lists.)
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

- **Which block:** a fixed block number (height), named in the draw request before the block exists. Bonneau, Clark and Goldfeder analysed exactly this. [4]
- **Why not a time:** each miner sets its block's time stamp, within limits: later than the median of the previous 11 blocks, and no more than 2 hours ahead. [5] So with any rule based on time, such as "the last block before noon" or "the first block after noon", the miner who finds a block near the cut-off could choose, by its time stamp, whether their block is the one used. That costs them nothing. With a fixed height, the only way to influence the value is to throw away a valid block at that height and give up its reward (3.125 bitcoin plus fees), and the replacement is just as random.
- **When it arrives:** not at a set time. A block 3 ahead typically comes in about 30 minutes, but occasionally takes more than an hour.
- **Settled:** the value is used once 2 more blocks are on top of block *N* (about another 20 minutes). Before that, the draw waits.
- **The value:** the block's hash, as 64 lowercase hexadecimal digits, as usually shown. The first 18 or so digits are always zero (that's the proof of work), which leaves about 180 unpredictable bits. That's plenty for a seed, since the seed is hashed anyway.

**Chain reorganisations.** Now and then two miners find a block at about the same time, and the network later drops one of them, replacing the newest block. Deeper replacements are very rare: the big ones in Bitcoin's history came from software faults, not attacks. Waiting for 2 blocks on top covers the usual case. The value is the hash of block *N* in the chain as it stands then, with both providers agreeing, and the headers are recorded in the draw result. If a deeper reorganisation ever replaced block *N* afterwards, the draw would stand, and the evidence would show exactly what the chain was when it was made. A fixed height is the least affected rule: a reorganisation can change the block at height *N*, but not which height is used.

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

### Public manual draw

Numbers drawn by hand in public: balls from a barrel, dice, cards, or a lottery's published result. The program can't get them from the internet, so the person running the draw types them in:

```bash
dotnet run -- draw state.draw.yaml --manual "7, 23, 31, 2, 40, 18, 9, 26, 14, 33"
```

- **Named in advance:** the draw request gives `manual`, the time of the draw, and `manual_form`, the VEC's description of it (such as "10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn"). The published draw file records both, so its fingerprint fixes them.
- **What the program checks:** only that the numbers are whole numbers (digits 0 to 9) separated by commas. It doesn't read the description, or check the count, the range, repeats, how much randomness the draw gives, or when it was held. These are for the VEC to decide and justify, in its own procedure, as is what happens if the draw can't be completed.
- **The value:** the numbers, written one way: no spaces, and no zeros in front, so `07, 23, 31` is `7,23,31`. So everyone who types in the same numbers gets the same seed.
- **Never left out:** without `--manual`, `draw` stops.
- **Evidence:** none in the draw result beyond the numbers and the description. `verify` checks that the numbers are written as the program writes them, and lists, as something the draw result can't show, that they are the numbers drawn, which the VEC's record of the draw shows.

### Random UChile

Random UChile, the University of Chile's randomness beacon, follows the same standard as NIST's. It isn't supported yet: in December 2026 its service returned only server errors.

## Verifying a draw result

```bash
dotnet run -- verify PUBLISHED.draw.yaml RESULT.result.yaml [--fingerprint HEX]
```

`verify` checks a published draw result without any seed source's website. Anyone can run it, at any time, even after a source's website has gone. The code is in `Verify.cs`. It:

1. reads the published draw file, which must be exactly what the program writes (see [Reading it](#the-published-draw-file)), and checks that its fingerprint is the one the draw result records (and the published one, if `--fingerprint` is given)
2. checks each seed source's value from the evidence in the draw result alone:
   - **NIST:** runs the draw's own NIST code against the pulses and certificates in the evidence, as if they were NIST's website. So the same rules decide again which pulse is used, which are skipped as invalid, or whether NIST is left out. Each pulse must link to the one before it, so the evidence can't leave a pulse out in between. The output values, the chain and NIST's signatures are checked. NIST's certificate is checked against the certificates that issued it, recorded in the evidence up to and including the root: each must be signed by the next, valid at the pulse's time, and ending in a root that signed itself. This computer's trusted certificate authorities aren't used, so the answer is the same on every computer, and stays the same after a root is retired.
   - **Bitcoin:** the headers of the block before, the block and the 2 on top: their hashes, links and proof of work.
   - **drand:** that the round is the first at or after the time, the League of Entropy's signature on it, and that the randomness is the SHA-256 of the signature.
   - **Ethereum:** that the block is the first at or after the time, and the three headers' hashes and links. The value is the next block's prevRandao.
   - **Public manual draw:** that the numbers are written as the program writes them. There is no other evidence.
3. checks that each source's written value is the one its evidence gives
4. combines the values into the seed, draws every draw again, and writes the whole draw result again, with the version the draw result names. The result must be the draw result given, byte for byte. So a draw result made by another version of the program, with the same method, verifies too.

It prints what it checked, then what the evidence can't show, which anyone can look up:

- that the Bitcoin block is still in Bitcoin's main chain (any block explorer shows its hash)
- that the Ethereum block was finalized (any Ethereum block explorer shows it)
- that a public manual draw's numbers are the ones drawn (the VEC's record of the draw shows them)
- that NIST's root certificate authority, which `verify` names with its SHA-256 fingerprint, was trusted when the draw was run (the draw checked this then; lists of trusted roots, such as Mozilla's, show which roots were trusted when)
- when NIST is left out with no pulse after its window in the evidence, that NIST published nothing more (NIST's beacon shows what it published)

A different method label fails: check the draw result with the version of the program that made it. A different version is noted, not failed.

The last line is `Verified.`, with exit code 0, or `NOT VERIFIED:` and the reason, with exit code 1.

## The draw result

The outcome of the draw, with the evidence to check it, made by `draw` and described for readers in [The draw result](../../UserDoc/05-The-draw-result.md). For example, from the [Nepean example](../../UserDoc/Examples/nepean-2026/), with most of the evidence left out here:

```yaml
# Draw result, made by the draw program from a published draw file.
# Don't edit it: any change gives a different fingerprint.
method: "VerifiableDraw v3"
version: "3.0.0+0123456789abcdef0123456789abcdef01234567"
election: "2026 Nepean District By-election"
published_draw_file:
  name: "nepean-2026.draw.yaml"
  fingerprint: "f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc"
seed:
  combined: "4699b123c69407847590700791c1ff886de938872d15594164ed5aafae781dd4"
  hashed_text: |-
    VerifiableDraw seed v1
    nist 2026-04-10T13:00:00+10:00 15 f658ffc9...
    bitcoin 944417 0000000000000000000186752d8212d0df886dd2165a9da207545a46182793f6
    drand 2026-04-10T13:00:00+10:00 6897551768954d394963be51cb72962ba4a7e897098c24d4b9224d17f4bdf7b6
    ethereum 2026-04-10T13:00:00+10:00 5dcece5d65c0fc865b075178b40216fd7df32e61226c6e888865acce7f198c2a
  sources:
    - source: "nist"
      time: "2026-04-10T13:00:00+10:00"
      window_minutes: 15
      used: true
      value: "f658ffc9..."
      evidence:
        previous:
          ...
    - source: "bitcoin"
      ...
draws:
  "Nepean District":
    draw_seed: "a37da5edc44a5841c4807d08a9f6a82601583d921e083efa54399804ee8136fd"
    seed: "d916171bc15fa69950b8c2c9aa921bded684e9c5530f41d72220ea1905e421e5"
    order:
      - position: 1
        entry: "WILDE, Milton (End Mass Immigration – Reform AU)"
      - position: 2
        entry: "HERCUS, Darren (Pauline Hanson's One Nation)"
      ...
```

The seed values are the real values the four sources published at those times. No verifiable draw was held, so the order is not the real ballot order.

### What each part is for

| Part | Why it's there |
| --- | --- |
| `method` | The method label, also used in every seed. |
| `version` | The program's version and the git commit it was built from. The commit identifies the code permanently. It shows the last commit, so it doesn't reveal uncommitted changes: an official draw must be run from a clean, committed copy. It doesn't affect any seed or order. |
| `election` | From the published draw file, so the draw result can be read on its own. |
| `published_draw_file` | The `name` of the published draw file the draw was run from, and its `fingerprint`. The fingerprint proves which draws and entries were used. |
| `seed.combined` | The seed. |
| `seed.hashed_text` | The text whose SHA-256 is the seed (see [Combining the sources](#combining-the-sources)). |
| `seed.sources` | For each source, in the published draw file's order: its `source`, and its `time` and `window_minutes` (NIST), `height` (Bitcoin), `time` (drand, Ethereum) or `time` and `form` (public manual draw), whether it was `used`, and its `value` or the reason it was `left_out`. A source left out stays in the list. Then its `evidence`, below (none for a manual draw). |
| `evidence` (NIST) | Every field of each NIST pulse involved, exactly as NIST published it: the `previous` pulse (showing the one used is the first at or after the time), any `skipped` invalid pulses with the reason, the `pulse` used, the first pulse `after_window` when none was valid, and NIST's `certificates` in PEM form, each with its `issuers`: the certificates that issued it, up to and including the root. Enough to check the output value, NIST's signature and the certificate's whole chain without NIST. |
| `evidence` (Bitcoin) | The `block` (height, hash, and the time its miner gave it), the number of `blocks_on_top`, the two `providers`, and every block header used (the block before, the block, and the 2 on top). Enough to check the hashes, links and proof of work without any provider. |
| `evidence` (drand) | The quicknet chain's details (chain hash, scheme, public key, start time and period), the `round` and its time, its `signature` and `randomness`, and the `relay` it came from. Enough to check the signature without drand. |
| `evidence` (Ethereum) | The two `providers`, and for the `previous` block, the `block` and the `next` block: number, hash, time, and every header field. Enough to check the hashes, links and value without any provider. |
| `draws` | Every draw, in the published draw file's order. Notes and `prepared_from` aren't repeated: they're in the published draw file. |
| `draw_seed` | The draw's draw seed, as in the published draw file. |
| `seed` (of a draw) | The draw's own seed, made as described in [How the draw works](#1-a-seed-for-each-draw). |
| `order` | The result: the draw's entries in the order drawn, each with its `position` (1 = first) and its `entry`, exactly as in the published draw file. |

### Rules

- **The draw result must be identical every time.** The same program, published draw file and seed values must produce exactly the same file, byte for byte. So it has no timestamps or other details of the run, draws in the published draw file's order, and the same text rules as the published draw file (every text value in double quotes; UTF-8, no byte order mark; `\n` line endings). The one exception to double quotes is `hashed_text`, written as a block so it reads exactly as hashed. Two people can then compare their results by comparing fingerprints.
- **The draw result never feeds back in.** No draw starts from a draw result. To check a draw, `verify` it: that checks the evidence in the draw result, then draws again from the published draw file and compares, byte for byte. Or re-run `draw` (which gets the same values from the sources) and compare the two files' draws. The evidence lets the values be checked even if a source's website is gone.

## References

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


## Files

| File | What it is |
| --- | --- |
| `Program.cs` | Starts the program. |
| `Cli.cs` | The `check`, `publish`, `draw`, `verify` and `seed` commands: reads the arguments and files, reports problems, and writes the files and their fingerprint files. |
| `DrawRequest.cs` | Reads a draw request and runs every check on it, giving the draws, tidied and ordered (`DrawPlan`). Converts Melbourne times with this computer's time zone data. |
| `Text.cs` | The text rules: tidying, the sort key and the order (`TextRules`), and quoting. Also used by `BallotDraw/Data/Candidates/BuildCandidates`. |
| `PublishedDrawFile.cs` | Writes the published draw file, and reads one, accepting only the exact form. |
| `Draw.cs` | Draw seeds, each draw's seed, the order of a draw's entries, and writing the draw result. |
| `Verify.cs` | Checks a draw result: rebuilds each source's result from its evidence and checks it, then writes the draw result again and compares it with the one given. |
| `Sources/SharedSeed.cs` | The seed sources, the window rule, combining the values into the seed, and writing the evidence into the draw result. |
| `Sources/NistBeacon.cs` | Gets a NIST Randomness Beacon pulse for a time (or for a window), and checks it. |
| `Sources/BitcoinBlock.cs` | Gets the Bitcoin block at a height from two providers, and checks it. |
| `Sources/Drand.cs` | Gets the drand quicknet round for a time, and checks its BLS signature. |
| `Sources/Ethereum.cs` | Gets the Ethereum RANDAO value for a time from two providers, and checks the block headers. |
| `Sources/Keccak.cs` | Keccak-256 and RLP encoding, which Ethereum uses for block hashes. |
| `BallotDrawHelper.cs` | The shuffle (`BallotDrawHelper`), kept as close to the VEC's original as possible. |
| `SeededRandom.cs` | The seeded random number stream (`SeededRandom`): SHA-256 in counter mode, with the bias rule. It also checks that a seed is given. |
| `VerifiableDraw.csproj` | The .NET project file (targets .NET 10, version 3.0.0, uses the YamlDotNet package to read YAML and Nethermind.Crypto.Bls to check drand's signatures). |
| `Tests/` | The tests and test data: a project of its own, left out of the program's build. See [`Tests/ReadMe.md`](Tests/ReadMe.md). |
| `.gitignore` | Keeps build output (`bin/`, `obj/`) out of git. |

## Copyright

`BallotDrawHelper.cs` starts from the VEC's code, so its copyright belongs to its authors and the VEC, as described in [`../VEC_2022/`](../VEC_2022/). Changes made here, and the other files, are covered by this repository's MIT licence.
