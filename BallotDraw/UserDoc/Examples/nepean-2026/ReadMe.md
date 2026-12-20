# Example: the 2026 Nepean District by-election

A complete verifiable draw for the Nepean District by-election, the most recent Victorian state by-election as at December 2026. Polling day was Saturday 2 May 2026. [1] It has a single draw. This is the example used throughout the user guides.

**No verifiable draw was held.** The seed sources are illustrative, so the order in the draw result is not the real ballot order. The seed values are the real values the four sources published at the time named.

## Files

| File | What it is |
| --- | --- |
| [`nepean-2026.request.yaml`](nepean-2026.request.yaml) | The draw request |
| [`nepean-2026.draw.yaml`](nepean-2026.draw.yaml), [`.sha256`](nepean-2026.draw.yaml.sha256) | The published draw file, and its fingerprint file |
| [`nepean-2026.result.yaml`](nepean-2026.result.yaml), [`.sha256`](nepean-2026.result.yaml.sha256) | The draw result, and its fingerprint file |

## The process

In the commands, `VerifiableDraw` stands for the draw program. From the top of the repository, that is `dotnet run --project BallotDraw/Code/VerifiableDraw --` (see [Running the draw](../../06-Running-the-draw.md#2-getting-the-program)). To run the steps yourself, put a copy of the draw request in a new, empty folder and run them there: the program never replaces a file that exists. Your files will have your program's version, so their fingerprints will differ from those shown here (see the [examples' ReadMe](../ReadMe.md#the-program-version-in-the-files)).

### 1. Write the draw request

The entries are the eight candidates and their parties, as the VEC published them in the by-election's results. [2] They are written in the style the [style guide](../../03-Style-guide.md) suggests: `SURNAME, Given name (Party)`, and the name only for HUTCHISON, Tracee, who had no party. They are listed in alphabetical order, though any order gives the same result.

The seed sources are NIST, drand and Ethereum at 1 pm on Friday 10 April 2026, when the VEC's ballot draw began, after nominations closed at noon. [3] Daylight saving had ended on Sunday 5 April, so this is 1 pm Australian Eastern Standard Time; the request is still written simply as Melbourne local time. The Bitcoin block, 944417, is the first one mined after that time.

```yaml
# Draw request for the 2026 Nepean District by-election.
# Example only: the seed sources are illustrative.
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
    - HERCUS, Darren (Pauline Hanson's One Nation)
    - HUTCHISON, Tracee
    - MARSH, Anthony (Liberal)
    - SMITH, Reade (Affordable Housing Now – Sustainable Australia Party)
    - THOMPSON, Renee (Legalise Cannabis)
    - WILDE, Milton (End Mass Immigration – Reform AU)
```

### 2. Check it

```bash
VerifiableDraw check nepean-2026.request.yaml
```

```
Election: 2026 Nepean District By-election
Prepared from: VEC Nepean District by-election results page, first preference results
Seed: nist at 2026-04-10T13:00:00+10:00 (Melbourne time 2026-04-10 13:00), window 15 minutes
  Warning: this time has already passed, so this value may already be public.
Seed: bitcoin block 944417, once 2 blocks are on top of it
  Warning: block 944417 has already been mined (the newest block is 980884), so its hash may already be public.
Seed: drand at 2026-04-10T13:00:00+10:00 (Melbourne time 2026-04-10 13:00)
  Warning: this time has already passed, so this value may already be public.
Seed: ethereum at 2026-04-10T13:00:00+10:00 (Melbourne time 2026-04-10 13:00)
  Warning: this time has already passed, so this value may already be public.
Draws: 1 draw, 8 entries
  Nepean District: 8 entries
Ready to publish.
```

The times are shown with `+10:00`, because daylight saving had ended. The warnings are there because the example was made after the seed times. In a real draw there would be none.

### 3. Make the published draw file

```bash
VerifiableDraw publish nepean-2026.request.yaml
```

After the same lines as `check`, it ends:

```
Wrote nepean-2026.draw.yaml and its fingerprint file nepean-2026.draw.yaml.sha256.
Fingerprint: f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc
Publish both files before the first seed time.
```

[The published draw file](../../04-The-published-draw-file.md#3-a-complete-example), section 3, shows the file and explains it.

### 4. Publish it, and check the entries

In a real draw, the VEC would publish the published draw file, its fingerprint file and the fingerprint before 1 pm. Candidates would check their entries, and anyone could check the fingerprint and the draw seed (see [The published draw file](../../04-The-published-draw-file.md#10-checking-the-published-draw-file), section 10).

### 5. Run the draw

At 1 pm the four sources published their values. Once Bitcoin block 944417 had 2 blocks on top of it, and Ethereum's blocks were final, the draw could be run:

```bash
VerifiableDraw draw nepean-2026.draw.yaml --fingerprint f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc
```

```
Published draw file: nepean-2026.draw.yaml, fingerprint f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc
Seed: nist at 2026-04-10T13:00:00+10:00: used, f658ffc97272f7b412452c386b576ba6534f29e5ff787355738a0a98a8e2f4431c57d7b8c3fe3c7b4b16dfceaea59f7344e1d6af42892a80594aaead867c99a5
Seed: bitcoin block 944417: used, 0000000000000000000186752d8212d0df886dd2165a9da207545a46182793f6
Seed: drand at 2026-04-10T13:00:00+10:00: used, 6897551768954d394963be51cb72962ba4a7e897098c24d4b9224d17f4bdf7b6
Seed: ethereum at 2026-04-10T13:00:00+10:00: used, 5dcece5d65c0fc865b075178b40216fd7df32e61226c6e888865acce7f198c2a
Seed: combined, 4699b123c69407847590700791c1ff886de938872d15594164ed5aafae781dd4
Wrote nepean-2026.result.yaml and its fingerprint file nepean-2026.result.yaml.sha256.
Fingerprint: f097b35f9796cae529d11f8b76ab9c958ece40ebbaeba83e81dd3b45b344ed27
Drew 1 draw. Publish both files.
```

This needs the internet. The values can be got at any time after they were published, so running this step today gives the same draw result.

[The draw result](../../05-The-draw-result.md#3-a-complete-example), section 3, shows the draw result and explains it. The order drawn is:

| Position | Entry |
| --- | --- |
| 1 | WILDE, Milton (End Mass Immigration – Reform AU) |
| 2 | HERCUS, Darren (Pauline Hanson's One Nation) |
| 3 | MARSH, Anthony (Liberal) |
| 4 | THOMPSON, Renee (Legalise Cannabis) |
| 5 | HEALY, Sianan (The Greens) |
| 6 | ANGELICO, Peter (Libertarian) |
| 7 | SMITH, Reade (Affordable Housing Now – Sustainable Australia Party) |
| 8 | HUTCHISON, Tracee |

### 6. Check the draw result

```bash
VerifiableDraw verify nepean-2026.draw.yaml nepean-2026.result.yaml --fingerprint f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc
```

This needs no internet. [Running the draw](../../06-Running-the-draw.md#7-checking-a-draw-result), section 7, shows its full output, which ends `Verified.`. Before that, it lists three things the evidence can't show, for you to check:

- **NIST:** that the root certificate authority, DigiCert Global Root G2, was trusted when the draw was run. The draw program found it trusted then, and it is still in the lists of trusted roots that operating systems use, such as Ubuntu's, which comes from Mozilla's.
- **Bitcoin:** that block 944417, with hash `0000000000000000000186752d8212d0df886dd2165a9da207545a46182793f6`, is still in Bitcoin's main chain. Any Bitcoin block explorer shows it.
- **Ethereum:** that block 24846502 was finalized. Any Ethereum block explorer shows it.

### 7. Check the fingerprints

In this folder, on Linux:

```bash
sha256sum -c nepean-2026.draw.yaml.sha256 nepean-2026.result.yaml.sha256
```

```
nepean-2026.draw.yaml: OK
nepean-2026.result.yaml: OK
```

## Sources

1. Victorian Electoral Commission, [State by-elections timeline](https://www.vec.vic.gov.au/results/state-election-results/state-by-elections-timeline): Nepean District by-election, Saturday 2 May 2026. Read 19 December 2026.
2. Victorian Electoral Commission, [Nepean District results](https://www.vec.vic.gov.au/results/state-election-results/state-by-elections-timeline/nepean-by-election-results/results-by-district/nepean-district-results), first preference results. Read 19 December 2026.
3. Victorian Electoral Commission, [2026 Nepean District by-election service plan](https://www.vec.vic.gov.au/-/media/ccebb2fe5a34487fa7b4e7ba2d28432b.pdf), Appendix 1, Election timeline: "FRI 10 APR … CLOSE OF NOMS (12 noon) with EM ballot draw from 1pm".
