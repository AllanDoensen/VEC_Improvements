# Example: the 2022 state election

A complete verifiable draw for the 2022 Victorian state election, drawn from a public manual draw alone. It has 101 draws: one for each of the 88 districts, a groups draw for each of the 8 regions, and an ungrouped candidates draw for the 5 regions that had ungrouped candidates.

**No verifiable draw was held.** The seed source is illustrative, and the numbers of the public manual draw were made up for the example: no such draw was held. So the orders in the draw result are not the real ballot orders.

## Files

| File | What it is |
| --- | --- |
| [`candidates_2022.request.yaml`](candidates_2022.request.yaml) | The draw request |
| [`candidates_2022.draw.yaml`](candidates_2022.draw.yaml), [`.sha256`](candidates_2022.draw.yaml.sha256) | The published draw file, and its fingerprint file |
| [`candidates_2022.result.yaml`](candidates_2022.result.yaml), [`.sha256`](candidates_2022.result.yaml.sha256) | The draw result, and its fingerprint file |

## The process

In the commands, `VerifiableDraw` stands for the draw program. From the top of the repository, that is `dotnet run --project BallotDraw/Code/VerifiableDraw --` (see [Running the draw](../../06-Running-the-draw.md#2-getting-the-program)). To run the steps yourself, put a copy of the draw request in a new, empty folder and run them there: the program never replaces a file that exists. Your files will have your program's version, so their fingerprints will differ from those shown here (see the [examples' ReadMe](../ReadMe.md#the-program-version-in-the-files)).

Lines marked `…` show where the program's output has been shortened here.

### 1. Write the draw request

The entries are the candidates and groups as the VEC published them in its 2022 results pages, written in the style the [style guide](../../03-Style-guide.md) suggests, as for [2026](../state-2026/ReadMe.md#1-write-the-draw-request). They are listed in alphabetical order, though any order gives the same result.

- **Two groups have no name.** Each is written as `Unnamed group`, with its candidates in brackets.
- **Narracan District** lists the candidates at the supplementary election held on 28 January 2023, because the 2022 election there failed after a candidate died. A note on the draw says so (see [Writing the draw request](../../02-Writing-the-draw-request.md#65-notes), section 6.5):

```yaml
  Narracan District:
    note: The 2022 election failed after a candidate died. These are the candidates at the supplementary election on 28 January 2023.
    entries:
      - ABELMAN, Michael (Liberal Democrats)
      - BLACKWELL, Leonie (Freedom Party of Victoria)
      # …
```

The seed source is a public manual draw (see [Writing the draw request](../../02-Writing-the-draw-request.md#54-a-public-manual-draw), section 5.4) at 4 pm on Friday 11 November 2022, the afternoon the VEC held its ballot draws, after nominations closed at noon. [1] Its form, set by the VEC, is 10 balls drawn from a barrel of 40.

The example uses the public manual draw alone. Of the internet sources, drand's quicknet chain, which the draw program uses, began in 2023, and the draw program can no longer check NIST's 2022 values, because NIST's certificate then chains to a root certificate authority that is no longer trusted.

The draw request was made by the BuildCandidates program, from the candidate list in [`Data/Candidates/candidates_2022.csv`](../../../Data/Candidates/candidates_2022.csv) (see [`Data/Candidates/`](../../../Data/Candidates/)). It is the same as `Data/Candidates/candidates_2022.request.yaml`, less the comment line saying which program made it. It begins:

```yaml
# Draw request for the 2022 Victorian state election.
# Example only: the seed sources are illustrative.
election: 2022 Victorian State Election
prepared_from: VEC 2022 results pages (first preference tables), checked against the VEC's 2022 district results spreadsheet; groups from each region's votes received spreadsheet

seed:
  manual: 2022-11-11 16:00
  manual_form: 10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn

draws:
  Albert Park District:
    - ANTUNOVIC, Elizabeth (Freedom Party of Victoria)
    - BRADEA, Viorel (Family First Victoria)
    - DRAGWIDGE, Georgie
```

### 2. Check it

```bash
VerifiableDraw check candidates_2022.request.yaml
```

```
Election: 2022 Victorian State Election
Prepared from: VEC 2022 results pages (first preference tables), checked against the VEC's 2022 district results spreadsheet; groups from each region's votes received spreadsheet
Seed: manual draw at 2022-11-11T16:00:00+11:00 (Melbourne time 2022-11-11 16:00): 10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn
Draws: 101 draws, 925 entries
  Albert Park District: 8 entries
…
  Narracan District: 11 entries, with a note
…
  Williamstown District: 8 entries
  Yan Yean District: 9 entries
Ready to publish.
```

There are no warnings: the timing of a public manual draw is for the VEC to manage. Check the totals: 101 draws, made up of 88 districts, 8 groups draws and 5 ungrouped candidates draws.

### 3. Make the published draw file

```bash
VerifiableDraw publish candidates_2022.request.yaml
```

After the same lines as `check`, it ends:

```
Wrote candidates_2022.draw.yaml and its fingerprint file candidates_2022.draw.yaml.sha256.
Fingerprint: 7c0e3dfeb11067d157c089a00fb776cc8d219bcf54f95614a2db7ccf17987ed3
Publish both files before the first seed time.
```

The published draw file records the manual draw's form, so everyone knows before the draw what will be drawn:

```yaml
seed:
  - source: "manual"
    time: "2022-11-11T16:00:00+11:00"
    form: "10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn"
```

### 4. Publish it, and check the entries

In a real draw, the VEC would publish the published draw file, its fingerprint file and the fingerprint before 4 pm. Candidates and parties would check their entries, and anyone could check the fingerprint and the draw seeds (see [The published draw file](../../04-The-published-draw-file.md#10-checking-the-published-draw-file), section 10).

### 5. Hold the public manual draw

At 4 pm the VEC holds the public manual draw, as its procedure sets out, and records and announces the numbers drawn. In this example, they are taken to be:

```
27, 4, 15, 36, 9, 22, 1, 30, 18, 11
```

### 6. Run the draw

The numbers are given with `--manual`. This step needs no internet:

```bash
VerifiableDraw draw candidates_2022.draw.yaml --fingerprint 7c0e3dfeb11067d157c089a00fb776cc8d219bcf54f95614a2db7ccf17987ed3 --manual "27, 4, 15, 36, 9, 22, 1, 30, 18, 11"
```

```
Published draw file: candidates_2022.draw.yaml, fingerprint 7c0e3dfeb11067d157c089a00fb776cc8d219bcf54f95614a2db7ccf17987ed3
Seed: manual draw at 2022-11-11T16:00:00+11:00: used, 27,4,15,36,9,22,1,30,18,11
Seed: combined, 542012cd1ebd4e16e6bf4f3aa1f2938fae7c4f1f3ee4e5e144d7ec1451b2780b
Wrote candidates_2022.result.yaml and its fingerprint file candidates_2022.result.yaml.sha256.
Fingerprint: 00fcb723130f6d6463aa3174b41dd110e72f808f3bb8122434fc6f2ecc4b5733
Drew 101 draws. Publish both files.
```

Check the numbers listed against the VEC's record of the draw before the draw result is published: a number typed wrongly gives a different result (see [Running the draw](../../06-Running-the-draw.md#62-a-public-manual-draw), section 6.2).

The draw result lists every draw's order. For example, Narracan District, which keeps its note only in the published draw file:

```yaml
  "Narracan District":
    draw_seed: "bd0076509858ec0a5e6d6ae943330e61a0de9d9538727ff28451881fb037f643"
    seed: "1386dcf712ffbb304be367edbe6fa370d998701441de3cc3851f542148fd7d74"
    order:
      - position: 1
        entry: "MURPHY, Casey (Pauline Hanson's One Nation)"
      - position: 2
        entry: "McCABE, Annemarie"
      # …
```

### 7. Check the draw result

```bash
VerifiableDraw verify candidates_2022.draw.yaml candidates_2022.result.yaml --fingerprint 7c0e3dfeb11067d157c089a00fb776cc8d219bcf54f95614a2db7ccf17987ed3
```

```
Published draw file: fingerprint 7c0e3dfeb11067d157c089a00fb776cc8d219bcf54f95614a2db7ccf17987ed3, as the draw result records, and it is exactly what the program writes, with every draw seed correct.
Seed: manual draw at 2022-11-11T16:00:00+11:00: used, 27,4,15,36,9,22,1,30,18,11. Checked: written as the program writes them.
Seed: 542012cd1ebd4e16e6bf4f3aa1f2938fae7c4f1f3ee4e5e144d7ec1451b2780b: the SHA-256 of the sources' values, as documented.
Draws: drew 101 draws again. The draw result is exactly what the program writes, byte for byte: every value, every piece of evidence, every draw's seed and every order.
Published draw file: its fingerprint is the one given with --fingerprint.
Not shown by the draw result: manual draw at 2022-11-11T16:00:00+11:00: that 27,4,15,36,9,22,1,30,18,11 are the numbers drawn (10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn). The VEC's record of the draw shows them.
Verified.
```

The one thing the draw result can't show is that these are the numbers drawn. Compare them with the VEC's record of the draw.

The seed can also be checked with standard tools (see [The draw result](../../05-The-draw-result.md#61-how-the-values-are-combined), section 6.1). On Linux:

```bash
printf 'VerifiableDraw seed v1\nmanual 2022-11-11T16:00:00+11:00 27,4,15,36,9,22,1,30,18,11' | sha256sum
```

This gives `542012cd1ebd4e16e6bf4f3aa1f2938fae7c4f1f3ee4e5e144d7ec1451b2780b`, the seed.

### 8. Check the fingerprints

In this folder, on Linux:

```bash
sha256sum -c candidates_2022.draw.yaml.sha256 candidates_2022.result.yaml.sha256
```

```
candidates_2022.draw.yaml: OK
candidates_2022.result.yaml: OK
```

## Sources

1. South Gippsland Sentinel-Times, [Nationals Brett Tessari draws top spot on ballot paper](https://sgst.com.au/news/nationals-brett-tessari-draws-top-spot-on-ballot-paper), November 2022: nominations closed at 12 noon on Friday 11 November 2022, and the VEC held its ballot draws that afternoon.
