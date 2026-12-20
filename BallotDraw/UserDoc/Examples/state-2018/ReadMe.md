# Example: the 2018 state election

A complete verifiable draw for the 2018 Victorian state election, drawn from a public manual draw alone. It has 100 draws: one for each of the 88 districts, a groups draw for each of the 8 regions, and an ungrouped candidates draw for the 4 regions that had ungrouped candidates.

**No verifiable draw was held.** The seed source is illustrative, and the numbers of the public manual draw were made up for the example: no such draw was held. So the orders in the draw result are not the real ballot orders.

## Files

| File | What it is |
| --- | --- |
| [`candidates_2018.request.yaml`](candidates_2018.request.yaml) | The draw request |
| [`candidates_2018.draw.yaml`](candidates_2018.draw.yaml), [`.sha256`](candidates_2018.draw.yaml.sha256) | The published draw file, and its fingerprint file |
| [`candidates_2018.result.yaml`](candidates_2018.result.yaml), [`.sha256`](candidates_2018.result.yaml.sha256) | The draw result, and its fingerprint file |

## The process

In the commands, `VerifiableDraw` stands for the draw program. From the top of the repository, that is `dotnet run --project BallotDraw/Code/VerifiableDraw --` (see [Running the draw](../../06-Running-the-draw.md#2-getting-the-program)). To run the steps yourself, put a copy of the draw request in a new, empty folder and run them there: the program never replaces a file that exists. Your files will have your program's version, so their fingerprints will differ from those shown here (see the [examples' ReadMe](../ReadMe.md#the-program-version-in-the-files)).

Lines marked `…` show where the program's output has been shortened here.

### 1. Write the draw request

The entries are the candidates and groups as the VEC published them in its archived 2018 results pages, written in the style the [style guide](../../03-Style-guide.md) suggests, as for [2026](../state-2026/ReadMe.md#1-write-the-draw-request). They are listed in alphabetical order, though any order gives the same result.

- **Party names are in capitals**, as the VEC's 2018 results pages write them, such as `BOND, Andrew (LIBERAL)`. The draw program doesn't interpret entries, so this makes no difference to it.
- **One group has no name.** It is written as `Unnamed group`, with its candidates in brackets.

The seed source is a public manual draw (see [Writing the draw request](../../02-Writing-the-draw-request.md#54-a-public-manual-draw), section 5.4) at 4 pm on Friday 9 November 2018, the day nominations closed [1]. The law requires the draw "as soon as practicable after noon on the final nomination day". [2] Its form, set by the VEC, is 10 balls drawn from a barrel of 40.

The example uses the public manual draw alone. The draw program can't use the internet sources as they were in 2018: drand's quicknet chain began in 2023 and Ethereum's random value in September 2022, NIST's 2018 values are in an older form, and Bitcoin blocks then had less proof of work than the program requires.

The draw request was made by the BuildCandidates program, from the candidate list in [`Data/Candidates/candidates_2018.csv`](../../../Data/Candidates/candidates_2018.csv) (see [`Data/Candidates/`](../../../Data/Candidates/)). It is the same as `Data/Candidates/candidates_2018.request.yaml`, less the comment line saying which program made it. It begins:

```yaml
# Draw request for the 2018 Victorian state election.
# Example only: the seed sources are illustrative.
election: 2018 Victorian State Election
prepared_from: VEC archived 2018 results pages (first preference tables); groups from each region's votes received spreadsheet

seed:
  manual: 2018-11-09 16:00
  manual_form: 10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn

draws:
  Albert Park District:
    - ARMSTRONG, Steven (SUSTAINABLE AUSTRALIA)
    - BARTLE, Jarryd (FIONA PATTEN'S REASON PARTY)
    - BOND, Andrew (LIBERAL)
```

### 2. Check it

```bash
VerifiableDraw check candidates_2018.request.yaml
```

```
Election: 2018 Victorian State Election
Prepared from: VEC archived 2018 results pages (first preference tables); groups from each region's votes received spreadsheet
Seed: manual draw at 2018-11-09T16:00:00+11:00 (Melbourne time 2018-11-09 16:00): 10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn
Draws: 100 draws, 660 entries
  Albert Park District: 7 entries
…
  Williamstown District: 6 entries
  Yan Yean District: 8 entries
  Yuroke District: 5 entries
Ready to publish.
```

There are no warnings: the timing of a public manual draw is for the VEC to manage. Check the totals: 100 draws, made up of 88 districts, 8 groups draws and 4 ungrouped candidates draws.

### 3. Make the published draw file

```bash
VerifiableDraw publish candidates_2018.request.yaml
```

After the same lines as `check`, it ends:

```
Wrote candidates_2018.draw.yaml and its fingerprint file candidates_2018.draw.yaml.sha256.
Fingerprint: 93ebac14e8791d3dc805f95a0a92bfd80c4290e341a9eb66e6adb02bfc0845e3
Publish both files before the first seed time.
```

The published draw file records the manual draw's form, so everyone knows before the draw what will be drawn:

```yaml
seed:
  - source: "manual"
    time: "2018-11-09T16:00:00+11:00"
    form: "10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn"
```

### 4. Publish it, and check the entries

In a real draw, the VEC would publish the published draw file, its fingerprint file and the fingerprint before 4 pm. Candidates and parties would check their entries, and anyone could check the fingerprint and the draw seeds (see [The published draw file](../../04-The-published-draw-file.md#10-checking-the-published-draw-file), section 10).

### 5. Hold the public manual draw

At 4 pm the VEC holds the public manual draw, as its procedure sets out, and records and announces the numbers drawn. In this example, they are taken to be:

```
12, 31, 7, 25, 3, 38, 19, 6, 33, 21
```

### 6. Run the draw

The numbers are given with `--manual`. This step needs no internet:

```bash
VerifiableDraw draw candidates_2018.draw.yaml --fingerprint 93ebac14e8791d3dc805f95a0a92bfd80c4290e341a9eb66e6adb02bfc0845e3 --manual "12, 31, 7, 25, 3, 38, 19, 6, 33, 21"
```

```
Published draw file: candidates_2018.draw.yaml, fingerprint 93ebac14e8791d3dc805f95a0a92bfd80c4290e341a9eb66e6adb02bfc0845e3
Seed: manual draw at 2018-11-09T16:00:00+11:00: used, 12,31,7,25,3,38,19,6,33,21
Seed: combined, c8e377796c65192f1692e0eccefb49f645713c1662ca8e228f803c7d0e786251
Wrote candidates_2018.result.yaml and its fingerprint file candidates_2018.result.yaml.sha256.
Fingerprint: 243799b8df233e86bcf7b81d895a43a5573a1fe8ee974618329c41abfbe54992
Drew 100 draws. Publish both files.
```

Check the numbers listed against the VEC's record of the draw before the draw result is published: a number typed wrongly gives a different result (see [Running the draw](../../06-Running-the-draw.md#62-a-public-manual-draw), section 6.2).

The draw result lists every draw's order. For example, Albert Park District:

```yaml
  "Albert Park District":
    draw_seed: "b30a295c89ad232b1ccbb79624a2a562a974ad3680169857b98335a04d1e330f"
    seed: "c8955d27ede1990ce03b0668f87484fea15ef25e02ca328a7713c73e7c869f6e"
    order:
      - position: 1
        entry: "TOSCANO, Joseph"
      - position: 2
        entry: "BOND, Andrew (LIBERAL)"
      # …
```

Its draw seed is the same as in the [2022](../state-2022/) and [2026](../state-2026/) examples, because a draw seed depends only on the draw's name. Its seed, and so its order, differ, because the seed differs.

### 7. Check the draw result

```bash
VerifiableDraw verify candidates_2018.draw.yaml candidates_2018.result.yaml --fingerprint 93ebac14e8791d3dc805f95a0a92bfd80c4290e341a9eb66e6adb02bfc0845e3
```

```
Published draw file: fingerprint 93ebac14e8791d3dc805f95a0a92bfd80c4290e341a9eb66e6adb02bfc0845e3, as the draw result records, and it is exactly what the program writes, with every draw seed correct.
Seed: manual draw at 2018-11-09T16:00:00+11:00: used, 12,31,7,25,3,38,19,6,33,21. Checked: written as the program writes them.
Seed: c8e377796c65192f1692e0eccefb49f645713c1662ca8e228f803c7d0e786251: the SHA-256 of the sources' values, as documented.
Draws: drew 100 draws again. The draw result is exactly what the program writes, byte for byte: every value, every piece of evidence, every draw's seed and every order.
Published draw file: its fingerprint is the one given with --fingerprint.
Not shown by the draw result: manual draw at 2018-11-09T16:00:00+11:00: that 12,31,7,25,3,38,19,6,33,21 are the numbers drawn (10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn). The VEC's record of the draw shows them.
Verified.
```

The one thing the draw result can't show is that these are the numbers drawn. Compare them with the VEC's record of the draw.

The seed can also be checked with standard tools (see [The draw result](../../05-The-draw-result.md#61-how-the-values-are-combined), section 6.1). On Linux:

```bash
printf 'VerifiableDraw seed v1\nmanual 2018-11-09T16:00:00+11:00 12,31,7,25,3,38,19,6,33,21' | sha256sum
```

This gives `c8e377796c65192f1692e0eccefb49f645713c1662ca8e228f803c7d0e786251`, the seed.

### 8. Check the fingerprints

In this folder, on Linux:

```bash
sha256sum -c candidates_2018.draw.yaml.sha256 candidates_2018.result.yaml.sha256
```

```
candidates_2018.draw.yaml: OK
candidates_2018.result.yaml: OK
```

## Sources

1. Wikipedia, [2018 Victorian state election](https://en.wikipedia.org/wiki/2018_Victorian_state_election), "Key dates": "9 November: Close of nominations for independent candidates" (party candidates closed on 8 November). Read 20 December 2026.
2. *Electoral Act 2002* (Vic), section 74(1). See [`BallotDraw/ReadMe.md`](../../../ReadMe.md), reference [4].
