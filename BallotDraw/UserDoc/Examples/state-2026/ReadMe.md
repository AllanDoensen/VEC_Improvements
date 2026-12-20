# Example: the 2026 state election

A complete verifiable draw for the 2026 Victorian state election, drawn from the four internet seed sources. It has 101 draws: one for each of the 88 districts, a groups draw for each of the 8 regions, and an ungrouped candidates draw for the 5 regions that had ungrouped candidates.

**No verifiable draw was held.** The seed sources are illustrative, so the orders in the draw result are not the real ballot orders. The seed values are the real values the four sources published at the time named.

## Files

| File | What it is |
| --- | --- |
| [`candidates_2026.request.yaml`](candidates_2026.request.yaml) | The draw request |
| [`candidates_2026.draw.yaml`](candidates_2026.draw.yaml), [`.sha256`](candidates_2026.draw.yaml.sha256) | The published draw file, and its fingerprint file |
| [`candidates_2026.result.yaml`](candidates_2026.result.yaml), [`.sha256`](candidates_2026.result.yaml.sha256) | The draw result, and its fingerprint file |

## The process

In the commands, `VerifiableDraw` stands for the draw program. From the top of the repository, that is `dotnet run --project BallotDraw/Code/VerifiableDraw --` (see [Running the draw](../../06-Running-the-draw.md#2-getting-the-program)). To run the steps yourself, put a copy of the draw request in a new, empty folder and run them there: the program never replaces a file that exists. Your files will have your program's version, so their fingerprints will differ from those shown here (see the [examples' ReadMe](../ReadMe.md#the-program-version-in-the-files)).

Lines marked `…` show where the program's output has been shortened here.

### 1. Write the draw request

The entries are the candidates and groups as the VEC published them when nominations closed: its candidate information spreadsheet, and each region's nominations page for the groups. They are written in the style the [style guide](../../03-Style-guide.md) suggests:

- **Districts:** one draw each, named such as `Albert Park District`. Each entry is `SURNAME, Given name (Party)`, or the name only for a candidate with no party.
- **Regions:** a groups draw, such as `Eastern Victoria Region, groups`, with each group's name; and, where there are any, an ungrouped candidates draw, with each candidate's name.
- **Seven groups have no name.** Each is written as `Unnamed group`, with its candidates in brackets.

The entries are listed in alphabetical order, though any order gives the same result.

The seed sources are NIST, drand and Ethereum at 4 pm on Monday 9 November 2026, the afternoon the VEC held its ballot draws, after nominations closed at noon. [1] The Bitcoin block, 975134, is the first one mined after that time.

The draw request was made by the BuildCandidates program, from the candidate list in [`Data/Candidates/candidates_2026.csv`](../../../Data/Candidates/candidates_2026.csv) (see [`Data/Candidates/`](../../../Data/Candidates/)). It is the same as `Data/Candidates/candidates_2026.request.yaml`, less the comment line saying which program made it. It begins:

```yaml
# Draw request for the 2026 Victorian state election.
# Example only: the seed sources are illustrative.
election: 2026 Victorian State Election
prepared_from: VEC candidate information spreadsheet, 9 November 2026; groups from each region's nominations page

seed:
  nist: 2026-11-09 16:00
  drand: 2026-11-09 16:00
  ethereum: 2026-11-09 16:00
  bitcoin: 975134

draws:
  Albert Park District:
    - BOLGER, Colleen (Victorian Socialists)
    - COOK, Andrew (Liberal Party of Australia - Victorian Division)
    - DRAGWIDGE, Georgie
```

### 2. Check it

```bash
VerifiableDraw check candidates_2026.request.yaml
```

```
Election: 2026 Victorian State Election
Prepared from: VEC candidate information spreadsheet, 9 November 2026; groups from each region's nominations page
Seed: nist at 2026-11-09T16:00:00+11:00 (Melbourne time 2026-11-09 16:00), window 15 minutes
  Warning: this time has already passed, so this value may already be public.
Seed: bitcoin block 975134, once 2 blocks are on top of it
  Warning: block 975134 has already been mined (the newest block is 980884), so its hash may already be public.
Seed: drand at 2026-11-09T16:00:00+11:00 (Melbourne time 2026-11-09 16:00)
  Warning: this time has already passed, so this value may already be public.
Seed: ethereum at 2026-11-09T16:00:00+11:00 (Melbourne time 2026-11-09 16:00)
  Warning: this time has already passed, so this value may already be public.
Draws: 101 draws, 838 entries
  Albert Park District: 7 entries
…
  Western Victoria Region, ungrouped candidates: 1 entry
  Williamstown District: 9 entries
  Yan Yean District: 8 entries
Ready to publish.
```

The times are shown with `+11:00`, because daylight saving applied. The warnings are there because the example was made after the seed times. In a real draw there would be none. Check the totals: 101 draws, made up of 88 districts, 8 groups draws and 5 ungrouped candidates draws.

### 3. Make the published draw file

```bash
VerifiableDraw publish candidates_2026.request.yaml
```

After the same lines as `check`, it ends:

```
Wrote candidates_2026.draw.yaml and its fingerprint file candidates_2026.draw.yaml.sha256.
Fingerprint: 2c846497b8103cb6228da87747b6387e236d3bb699d7c0e00c4918c7b27f7e2c
Publish both files before the first seed time.
```

The draws are sorted by name, so a region's draws fall among the districts (see [The published draw file](../../04-The-published-draw-file.md#9-a-general-election), section 9).

### 4. Publish it, and check the entries

In a real draw, the VEC would publish the published draw file, its fingerprint file and the fingerprint before 4 pm. Candidates and parties would check their entries, and anyone could check the fingerprint and the draw seeds (see [The published draw file](../../04-The-published-draw-file.md#10-checking-the-published-draw-file), section 10).

A draw seed depends only on the draw's name, so it is the same at every election. `Albert Park District` has the draw seed `b30a295c89ad232b1ccbb79624a2a562a974ad3680169857b98335a04d1e330f` in this example and in the 2018 and 2022 examples.

### 5. Run the draw

At 4 pm the four sources published their values. Once Bitcoin block 975134 had 2 blocks on top of it, and Ethereum's blocks were final, the draw could be run:

```bash
VerifiableDraw draw candidates_2026.draw.yaml --fingerprint 2c846497b8103cb6228da87747b6387e236d3bb699d7c0e00c4918c7b27f7e2c
```

```
Published draw file: candidates_2026.draw.yaml, fingerprint 2c846497b8103cb6228da87747b6387e236d3bb699d7c0e00c4918c7b27f7e2c
Seed: nist at 2026-11-09T16:00:00+11:00: used, 90dec80acdc9913b36ac735327f378bcbe726052d817608fd8bc01b33b6413f93f8b39edc36fb0af4dc41620218d4407d0828f061062d50889527154757dfcc6
Seed: bitcoin block 975134: used, 000000000000000000013ac62396f8076e6f7eade951d8bd1592783d4db2210e
Seed: drand at 2026-11-09T16:00:00+11:00: used, 9aa6af5b6db04d15b93e70755c98da054db701657f945a077e0c4ed3b29e2c51
Seed: ethereum at 2026-11-09T16:00:00+11:00: used, 3dc2d3dd765bbb6916d3ba820a97da4e8f364217325a97c26d00116e01bb0f98
Seed: combined, 7cb3f649165843e5f5a0469542f0dc076892410000f3107d14085312b8d87d4d
Wrote candidates_2026.result.yaml and its fingerprint file candidates_2026.result.yaml.sha256.
Fingerprint: 64422233ecdd3a042a1be5782a568f139c7e56dedb05dbf5227c1c30a4268c51
Drew 101 draws. Publish both files.
```

This needs the internet. The values can be got at any time after they were published, so running this step today gives the same draw result.

The draw result lists every draw's order. For example, Albert Park District:

```yaml
  "Albert Park District":
    draw_seed: "b30a295c89ad232b1ccbb79624a2a562a974ad3680169857b98335a04d1e330f"
    seed: "ff3c67faa1ffb8aa5449155aaa3c887ae330fe7acecc63d847175bd667f1ab16"
    order:
      - position: 1
        entry: "COOK, Andrew (Liberal Party of Australia - Victorian Division)"
      - position: 2
        entry: "KING, Adrian William"
      # …
```

### 6. Check the draw result

```bash
VerifiableDraw verify candidates_2026.draw.yaml candidates_2026.result.yaml --fingerprint 2c846497b8103cb6228da87747b6387e236d3bb699d7c0e00c4918c7b27f7e2c
```

This needs no internet. It lists what it checked, then what the evidence can't show, then `Verified.`:

```
Published draw file: fingerprint 2c846497b8103cb6228da87747b6387e236d3bb699d7c0e00c4918c7b27f7e2c, as the draw result records, and it is exactly what the program writes, with every draw seed correct.
Seed: nist at 2026-11-09T16:00:00+11:00: used, 90dec80acdc9913b36ac735327f378bcbe726052d817608fd8bc01b33b6413f93f8b39edc36fb0af4dc41620218d4407d0828f061062d50889527154757dfcc6. Checked: pulse 2019758 is the first valid pulse in the window (the pulse before it is at 2026-11-09T04:59:00.000Z), its output value, its link to the pulse before it, NIST's certificate and its whole chain to the root (from the evidence alone), and NIST's signature.
Seed: bitcoin block 975134: used, 000000000000000000013ac62396f8076e6f7eade951d8bd1592783d4db2210e. Checked: the hashes, links and proof of work of blocks 975133 to 975136 (2 on top).
Seed: drand at 2026-11-09T16:00:00+11:00: used, 9aa6af5b6db04d15b93e70755c98da054db701657f945a077e0c4ed3b29e2c51. Checked: round 33799012 is the first at or after the time, the League of Entropy's signature on it, and randomness = SHA-256(signature).
Seed: ethereum at 2026-11-09T16:00:00+11:00: used, 3dc2d3dd765bbb6916d3ba820a97da4e8f364217325a97c26d00116e01bb0f98. Checked: block 26375099 is the first at or after the time, the three headers' hashes and links, and the value is block 26375100's prevRandao.
Seed: 7cb3f649165843e5f5a0469542f0dc076892410000f3107d14085312b8d87d4d: the SHA-256 of the sources' values, as documented.
Draws: drew 101 draws again. The draw result is exactly what the program writes, byte for byte: every value, every piece of evidence, every draw's seed and every order.
Published draw file: its fingerprint is the one given with --fingerprint.
Not shown by the draw result: nist at 2026-11-09T16:00:00+11:00: that NIST's certificate authority was trusted when the draw was run. The evidence shows NIST's certificate chains to the root "DigiCert Global Root G2" (SHA-256 fingerprint cb3ccbb76031e5e0138f8dd39a23f9de47ffc35e43c1144cea27d46a5ab1cb5f); the draw checked then that this root was trusted. Lists of trusted roots, such as Mozilla's, show which roots were trusted when.
Not shown by the draw result: bitcoin block 975134: that it is still in Bitcoin's main chain. Any block explorer shows block 975134's hash.
Not shown by the draw result: ethereum at 2026-11-09T16:00:00+11:00: that block 26375100 was finalized. Any Ethereum block explorer shows block 26375100's hash and whether it's finalized.
Verified.
```

Check the three things the evidence can't show:

- **NIST:** that the root certificate authority, DigiCert Global Root G2, was trusted when the draw was run. The draw program found it trusted then, and it is still in the lists of trusted roots that operating systems use, such as Ubuntu's, which comes from Mozilla's.
- **Bitcoin:** that block 975134, with hash `000000000000000000013ac62396f8076e6f7eade951d8bd1592783d4db2210e`, is still in Bitcoin's main chain. Any Bitcoin block explorer shows it.
- **Ethereum:** that block 26375100 was finalized. Any Ethereum block explorer shows it.

### 7. Check the fingerprints

In this folder, on Linux:

```bash
sha256sum -c candidates_2026.draw.yaml.sha256 candidates_2026.result.yaml.sha256
```

```
candidates_2026.draw.yaml: OK
candidates_2026.result.yaml: OK
```

## Sources

1. Victorian Electoral Commission, [Become a state election candidate](https://vec.vic.gov.au/candidates-and-parties/become-a-state-election-candidate): nominations for the 2026 election closed at 12 noon on Monday 9 November 2026, and the ballot draws were held that afternoon.
