# The published draw file

This guide explains the published draw file: what it is, what is in it, and how to check it. It is for VEC staff who publish it, and for candidates, parties and anyone else who checks it. The terms used here are defined in the [overview](01-Overview.md#4-key-terms).

## 1. What the published draw file is

The published draw file is the exact, final statement of a ballot draw, published before the draw takes place. It fixes:

- every draw to be made, with its entries
- the seed sources, and when each value will be taken
- the method the draw will follow

The draw is run from the published draw file, and from nothing else. Once it is published, nothing in it can change without everyone being able to tell.

## 2. How it is made

VEC staff never write the published draw file. The draw program makes it from the draw request (see [Writing the draw request](02-Writing-the-draw-request.md)):

1. Staff write the draw request.
2. The draw program checks the draw request. If it finds any errors, staff fix them and run the check again.
3. Once the draw request passes, the draw program writes the published draw file and its fingerprint file.
4. The VEC publishes both files, before any of the seed values exist.

Nobody edits the published draw file. To change anything in it, staff correct the draw request and the program makes a new published draw file, with a new fingerprint. As with the first, every seed time in it must still be in the future when it is published.

The same draw request, with the same version of the draw program, always gives exactly the same published draw file, on any computer.

## 3. A complete example

This is the published draw file for the 2026 Nepean District by-election. The seed sources and the program version are illustrative: no verifiable draw was held. It is the [Nepean example](Examples/nepean-2026/), which has the draw request it was made from.

The file `nepean-2026.draw.yaml`:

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
      - "HEALY, Sianan (The Greens)"
      - "HERCUS, Darren (Pauline Hanson's One Nation)"
      - "HUTCHISON, Tracee"
      - "MARSH, Anthony (Liberal)"
      - "SMITH, Reade (Affordable Housing Now – Sustainable Australia Party)"
      - "THOMPSON, Renee (Legalise Cannabis)"
      - "WILDE, Milton (End Mass Immigration – Reform AU)"
```

Its fingerprint file, `nepean-2026.draw.yaml.sha256`:

```
f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc  nepean-2026.draw.yaml
```

## 4. What is in it

| Part | What it is |
| --- | --- |
| Header comment | Two fixed lines saying what the file is. They are the same in every published draw file. |
| `method` | The name and version of the draw method. It fixes the rules the draw will follow: how the seed sources are combined, how each draw's seed is made, and how the entries are put in order. |
| `version` | The version of the draw program that made the file: its release number, then the identifier of the exact program code it was built from. It shows which program made the file. It doesn't affect the draw: any version of the program that uses the same method gives the same result. |
| `election` | The name of the election, from the draw request. |
| `prepared_from` | Where the entries came from, from the draw request. |
| `seed` | The seed sources, in a fixed order, each with the exact time its value will be taken or, for Bitcoin, the block number. A public manual draw also has its `form`: the VEC's description of the draw, from `manual_form` in the draw request. |
| `draws` | Every draw, in a fixed order. |
| Draw name | The name of each draw, such as `Nepean District`. |
| `draw_seed` | The draw's own seed, worked out from the method and the draw's name. See section 6. |
| `note` | Optional. Anything a reader should know about the draw. It has no effect on the draw. See section 8. |
| `entries` | The draw's entries, in a fixed order. |

## 5. One exact form

The draw program writes everything in one exact form, so that a draw request, with a given version of the program, can only ever give one published draw file. Compared with the draw request:

- **Times are exact.** Each time is written with its offset from Coordinated Universal Time: `+10:00` when Melbourne is on standard time, and `+11:00` during daylight saving. Nobody needs to know whether daylight saving applied in order to read it.
- **Nothing is left implied.** Settings that have a default, such as how long to wait for a NIST value, are written out. The NIST window, written `nist_window_minutes` in the draw request, is written `window_minutes` under the NIST source here.
- **The seed sources are in a fixed order:** NIST, Bitcoin, drand, Ethereum, then a public manual draw. The method combines their values in this order, whatever order the draw request lists them in.
- **The draws are sorted by name, and the entries within each draw are sorted.** The order of the entries affects the result, so it must be one that nobody chose. The exact rule is in section 5.1.
- **All text is tidied and quoted.** Extra spaces are removed, letters with accents are stored in one standard way, and every text value is in double quotes. Numbers, such as the NIST window and the Bitcoin block number, are written without quotes.
- **The file itself has one form:** UTF-8 text, with each line ending in a single line feed character.
- **Comments in the draw request are left out.** Use a `note` for anything readers should see (section 8).

### 5.1 The sort order

The draws, and the entries within each draw, are put in a fixed sort order. It is close to alphabetical order, but it is defined exactly, so that every computer gives the same order whatever its language settings. Ordinary sorting, such as in a spreadsheet, can order apostrophes, hyphens and accented letters differently from one computer to another, so it can't be used.

The sort order is part of the method. It doesn't make the draw any more or less fair: any fixed order would do, because it is settled before the seed exists. What matters is that it is exact, and the same for everyone.

**The rule.** Two pieces of text, such as two entries, are put in order by their **sort keys**. The sort key of a piece of text is made in three steps:

1. Decompose the text into its basic characters (Unicode normalisation form NFKD). This separates each accented letter into its letter and its accent, and replaces special forms of characters, such as the single-character "ﬁ" ligature, with their ordinary equivalents.
2. Remove every accent and other non-spacing mark (Unicode general category Mn).
3. Make every letter lower case (the Unicode simple lower case mapping).

Two sort keys are compared character by character, by each character's Unicode number, and the first difference decides. If one is the start of the other, the shorter comes first.

Two entries in the same draw can never have the same sort key, and neither can two draw names: the draw program treats either as an error in the draw request (see [Writing the draw request](02-Writing-the-draw-request.md#63-entries-that-look-the-same), section 6.3). So the sort keys alone always decide the order.

**What this means in practice.**

| Example | Order | Why |
| --- | --- | --- |
| `de BONO` and `DOLAN` | `de BONO`, then `DOLAN` | Capitals don't count: the sort keys are `de bono` and `dolan`. |
| `DOLEJŠÍ` and `DOLEJSKY` | `DOLEJŠÍ`, then `DOLEJSKY` | Accents don't count: the sort key of `DOLEJŠÍ` is `dolejsi`. |
| `SMITH, John` and `SMITHERS, Ann` | `SMITH, John`, then `SMITHERS, Ann` | A comma comes before every letter. |
| `O'BRIEN, John` and `OAKES, Ann` | `O'BRIEN, John`, then `OAKES, Ann` | An apostrophe comes before every letter. A dictionary might put these the other way round. |
| `SMITH, John` and `SMITH, John (Liberal)` | `SMITH, John`, then `SMITH, John (Liberal)` | The shorter comes first when it is the start of the longer. |

In general: a space comes before punctuation, most punctuation comes before digits, and digits come before letters. Characters outside the basic Latin letters, such as the en dash (–) in some party names, come after all the basic Latin letters. Characters from other scripts, such as Greek or Chinese, are ordered by their Unicode numbers, which is fixed but not alphabetical in that script.

## 6. Draw seeds

### 6.1 Why each draw has a draw seed

Text can differ in ways nobody can see: a space at the end, two different kinds of dash, or an accented letter stored in two different ways. If a draw depended directly on the text of its name, two copies of a name that look identical could give different results, and there could be an argument about which was right.

The draw seed removes that doubt. It is worked out from the draw's name when the published draw file is made, and published with it. If anyone's copy of a name differs in any way, their draw seed won't match the published one, and the difference shows up before the draw, while it can still be fixed. At the draw itself, only the draw seed is used. It is written in hexadecimal digits, which have no hidden variations.

### 6.2 How a draw seed is worked out

A draw seed is the SHA-256 hash of two lines of text: the method, then the draw's name, exactly as they appear in the published draw file but without the quote marks, with no line break at the end. Inside the quote marks, a double quote is written `\"` and a backslash `\\`: use the character itself, `"` or `\`.

Anyone can work it out with standard tools. On Linux:

```bash
printf 'VerifiableDraw v3\nNepean District' | sha256sum
```

On macOS:

```bash
printf 'VerifiableDraw v3\nNepean District' | shasum -a 256
```

On Windows, in PowerShell:

```powershell
$text = "VerifiableDraw v3`nNepean District"
$hash = [Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($text))
([BitConverter]::ToString($hash) -replace '-', '').ToLower()
```

Each gives `a37da5edc44a5841c4807d08a9f6a82601583d921e083efa54399804ee8136fd`, the draw seed in the example.

The draw program does the same calculation again when it runs the draw, and stops if any draw seed doesn't match its draw's name.

### 6.3 How the draw seed is used

When the seed sources' values are out, the draw program combines them into the seed. Each draw's result then comes from the seed and that draw's draw seed together. So every draw gets its own, independent result from the one seed.

The entries are not part of the draw seed. They are fixed by the published draw file and its fingerprint, before the seed exists.

### 6.4 Draw seeds can be known early

A draw seed depends only on the method and the draw's name. District and region names are known long before nominations close, so their draw seeds can be worked out, and published if the VEC wishes, well in advance.

## 7. The fingerprint

### 7.1 What it is

The fingerprint is the SHA-256 hash of the whole published draw file. Any change to the file, even one character, gives a different fingerprint. The draw program writes it to a fingerprint file, named after the published draw file with `.sha256` on the end, in the standard form that common tools can check.

The VEC publishes the fingerprint file with the published draw file. Anyone who has the same fingerprint has exactly the same file.

### 7.2 Checking the fingerprint

Put the published draw file and its fingerprint file in the same folder, then run, on Linux:

```bash
sha256sum -c nepean-2026.draw.yaml.sha256
```

On macOS:

```bash
shasum -a 256 -c nepean-2026.draw.yaml.sha256
```

Both print `nepean-2026.draw.yaml: OK` if the file matches.

On Windows, in PowerShell:

```powershell
(Get-FileHash nepean-2026.draw.yaml -Algorithm SHA256).Hash.ToLower()
```

This prints the fingerprint. Compare it with the one in the fingerprint file.

Check the fingerprint against the one the VEC published, not only against a fingerprint file that came with your copy of the file.

## 8. Notes

A draw can have a `note`: free text for anything a reader of the published draw file should know. For example, from the [2022 state election example](Examples/state-2022/):

```yaml
  "Narracan District":
    draw_seed: "bd0076509858ec0a5e6d6ae943330e61a0de9d9538727ff28451881fb037f643"
    note: "The 2022 election failed after a candidate died. These are the candidates at the supplementary election on 28 January 2023."
    entries:
      - "ABELMAN, Michael (Liberal Democrats)"
      - "BLACKWELL, Leonie (Freedom Party of Victoria)"
```

A note is part of the published draw file, so it is covered by the fingerprint. It has no effect on the draw. Notes are written in the draw request (see [Writing the draw request](02-Writing-the-draw-request.md#65-notes), section 6.5).

## 9. A general election

At a general election, the published draw file has every draw for the election, sorted by name. This excerpt from the [2022 state election example](Examples/state-2022/) shows a district and a region's two draws. Lines marked `# …` show where parts have been left out of this guide; they are not in the file.

```yaml
draws:
  # …
  "Northcote District":
    draw_seed: "1cf97b4948e1418f027af2e084ce2eae0cce683ec46d688e1355b24d5982d171"
    entries:
      # …
  "Northern Metropolitan Region, groups":
    draw_seed: "3924e8438b186723a160f3cb3f608b59d23ce5d7779aaf3cc707ccc954ff184f"
    entries:
      - "Angry Victorians Party"
      - "Animal Justice Party"
      # … 22 groups in all
  "Northern Metropolitan Region, ungrouped candidates":
    draw_seed: "c82b4cfd86a29110d33eea0a7207332149c92477de1a784a909570db54a7012f"
    entries:
      - "MANCELL, Colin John"
```

Because the draws are sorted by name, a region's draws can fall among the districts: `Northcote District` comes before `Northern Metropolitan Region, groups`. The VEC can choose draw names that keep related draws together (see the [style guide](03-Style-guide.md)).

A draw with one entry, like the ungrouped candidates draw above, is included like any other. Its result can only be that entry in position 1.

## 10. Checking the published draw file

Once the published draw file is published, and before the seed times, candidates, parties and anyone else can check it:

1. **Check the fingerprint** against the one the VEC published (section 7.2). This confirms you have the right file.
2. **Find your draw** by its name.
3. **Check your entry.** Make sure it is in the right draw and written exactly as it should be: name, spelling, capitals, accents, and anything else the VEC's style includes, such as a party.
4. **Check the seed sources.** Every time must still be in the future when the file is published, and the Bitcoin block must not yet exist.
5. **If you wish, check the draw seed** of your draw (section 6.2).

Report any error to the VEC straight away, before the seed times. The draw program can't tell whether a name is spelt correctly: that check is yours.
