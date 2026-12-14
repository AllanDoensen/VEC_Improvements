# Verifiable draw

Code for the proposed publicly verifiable ballot draw. See the proposal in [`BallotDraw/ReadMe.md`](../../ReadMe.md).

## Status

Started from an exact copy of the VEC's 2022 code in [`../VEC_2022/`](../VEC_2022/), and being changed step by step towards a verifiable draw.

### Changes so far

1. **`GenerateRandomPositions` takes a seed.** It's now `GenerateRandomPositions(int count, byte[] seed)`. All its random numbers come from the seed, so the same count and seed always give the same result. The shuffle itself is unchanged. The seeded random number stream is in its own file, `SeededRandom.cs`, so `BallotDrawHelper.cs` stays as close to the VEC's original as possible: it differs by three lines (the new `seed` parameter, creating the `SeededRandom`, and calling it in place of `RandomNumberGenerator`). Run `diff ../VEC_2022/BallotDrawHelper.cs BallotDrawHelper.cs` to see them.
2. **A full draw from an input file.** The program reads the candidate lists for every seat from a YAML input file, gives each seat its own seed made from one shared seed, draws every seat, and writes the result to a YAML output file.

Still to do: combine several public random sources into the shared seed (for now, the shared seed is given directly), and handle Council groups.

## What the program must do

Take two inputs:

1. **The candidate lists** for an election, in a fixed, published format. See [Input file](#input-file).
2. **The seed**, a public random value taken from the sources named in advance. See [`SeedSources.md`](../../SeedSources.md).

From these, produce the ballot order. It must:

- **Give the same result for the same inputs.** Anyone who runs it, on any machine, gets the identical order.
- **Be unbiased.** Every order is equally likely, given a random seed.
- **Be simple and open.** Short enough for parties, candidates and the public to read and check for themselves.
- **Handle every election in one run.** All 96 draws (88 districts and 8 regions) from one seed, with each election getting its own independent order.

## Usage

You need the .NET SDK first: see [`Setup/`](../../../Setup/). Then:

```bash
cd BallotDraw/Code/VerifiableDraw
dotnet run -- INPUT.yaml SEED [OUTPUT.yaml]
```

- `INPUT.yaml`: the candidate lists. See [Input file](#input-file).
- `SEED`: the shared seed, as hexadecimal (an even number of digits, any case).
- `OUTPUT.yaml`: where to write the result. If left out, the result is printed.

For example, to draw the 2026 candidates with a test seed:

```bash
SEED=$(printf 'test seed' | sha256sum | cut -d' ' -f1)
dotnet run -- ../../../Data/Candidates/candidates_2026.yaml $SEED result.yaml
```

Run it again with the same input and seed and you get exactly the same file.

## How the draw works

The method is simple enough to rebuild in any language from this description.

### 1. A seed for each seat

Each seat's seed is the SHA-256 of four lines of UTF-8 text, joined by `\n`, with no newline at the end:

```
VerifiableDraw v1
<the shared seed, as lowercase hex>
<the house: Assembly or Council>
<the seat name, exactly as in the input file>
```

So every seat gets its own independent draw from the one shared seed, and anyone can check a seat's seed with a standard tool, without this program:

```bash
printf 'VerifiableDraw v1\n<shared seed>\nAssembly\nAlbert Park District' | sha256sum
```

- **The version label** `VerifiableDraw v1` means that if the method ever changes, the label changes too, and so does every seed. Results from different methods can't be confused.
- **The newlines** keep the parts apart, so there's exactly one way to read the text. A seat name can't contain a newline.
- **The candidate list is deliberately not part of the seed.** The seed isn't known until after the lists are fixed, so including them would add no protection. And if a list had to be corrected after the draw, only that seat would need re-drawing. The output records the input file's fingerprint, which proves which lists were used.

### 2. A stream of random numbers from the seat's seed

Block *k* of the stream is SHA-256(seat seed followed by *k*), where *k* counts 0, 1, 2 and so on, written as 8 bytes with the most significant byte first. Each 32-byte block is read as eight 32-bit numbers, most significant byte first.

### 3. Each number turned into a choice without bias

To pick from *m* options, take the next number *v*. If *v* is at or above the largest multiple of *m* that is no more than 2^32, throw it away and take the next one. Otherwise, the choice is *v* mod *m*. This makes every option exactly equally likely.

### 4. The shuffle, as the VEC does it

Number the seat's candidates 1 to *n* in the order the input file lists them. Start with the list 1 to *n*. Repeatedly pick one remaining number using step 3, add it to the result and remove it from the list. The first number picked is the candidate at ballot position 1, the second at position 2, and so on.

### Checks

- Known inputs and the results they must give (test vectors) are in [`../VerifiableDraw.Tests/`](../VerifiableDraw.Tests/).
- A separate version of the whole method, written in Python from this description alone (a one-off check, not kept in this repository), produced output files **byte-identical** to the C# program's for the 2018, 2022 and 2026 candidate lists (96 seats each).
- A seat seed calculated with `printf ... | sha256sum` matched the seed in the program's output.
- Over 60,000 different seeds, all 24 possible orders of 4 candidates came up about equally often (2,422 to 2,600 times each, against an expected 2,500).

### Why not use C#'s built-in `System.Random`?

`System.Random` can be given a seed, but Microsoft doesn't guarantee that the same seed gives the same sequence across major versions of .NET. Its documentation says you shouldn't assume it will. [1] In practice the seeded version has stayed the same so far, but that's a habit, not a promise.

A ballot draw must give the same result for anyone who re-checks it, on any version of .NET or in any other language, possibly years later. So this code uses SHA-256 instead. SHA-256 is a fixed, published standard (FIPS 180-4), it gives the same output everywhere, and it's available in almost every programming language. The rest of the method is a few lines of code in this repository, described above.

[1] Microsoft Learn, [System.Random class](https://learn.microsoft.com/en-us/dotnet/fundamentals/runtime-libraries/system-random).

## Input file

The candidate lists, in the YAML format described in [`Data/Candidates/`](../../../Data/Candidates/): for each house and seat, the candidates' names and parties, in alphabetical order. The files there for 2018, 2022 and 2026 are examples. The input doesn't include any ballot order, because that's what the draw produces.

The order of candidates in the input matters. The program numbers them in the order it reads them, so everyone checking a draw must start from the identical file. Alphabetical order makes that list easy to produce and check.

## Output file

The output gives the ballot order for every seat, and records everything needed to re-run the draw and get the same answer. It's YAML, shaped like the input:

```yaml
# Ballot draw result. Anyone can check it by running the same
# program on the same input file with the same seed.
draw:
  method: "VerifiableDraw v1"
  version: "1.0.0+c4a758b1e5a5ad2305140c92f26dc760d414ae44"
  input:
    file: "candidates_2026.yaml"
    sha256: "c8f13de57370e7479ea4b792933e9909402686a5970b5c43c77b0c7e7e322436"
  seed:
    combined: "235be5ab8ea6a27a89e1b5c8b98a53eac4a791f3263c173420aba8dea3283363"
assembly:
  "Albert Park District":
    seed: "4607749e7ea6f6002c743c677e696ce9a89c8d2d0f46ae412bd5290439321388"
    ballot:
      - position: 1
        name: "TAYLOR, Nina"
        party: "Australian Labor Party - Victorian Branch"
      - position: 2
        name: "BOLGER, Colleen"
        party: "Victorian Socialists"
      - position: 3
        name: "KING, Adrian William"
      ...
council:
  "Eastern Victoria Region":
    ...
```

This is real output, from the 2026 candidate lists with the test seed SHA-256("test seed"). It is not a prediction of any real draw.

### What each part is for

| Part | Why it's there |
| --- | --- |
| `draw.method` | The method label, also used in every seat's seed. |
| `draw.version` | The program's version and the git commit it was built from. A draw can only be re-checked with the same method, and the commit identifies the code permanently. It shows the last commit, so it doesn't reveal uncommitted changes: an official draw must be run from a clean, committed copy. |
| `draw.input.sha256` | The SHA-256 fingerprint of the input file. It proves which candidate lists were used. Changing even one character of the input changes the fingerprint. |
| `draw.seed.combined` | The shared seed. |
| `seed` for each seat | The seat's own seed, made as described in [How the draw works](#1-a-seed-for-each-seat). |
| `ballot` | The result: candidates in ballot paper order, with their `position` (1 = top). `party` is left out for candidates with no party, as in the input. |

Not done yet: `draw.seed.sources`, listing each public random value used to make the shared seed. That waits until the way sources are combined is decided.

### Rules

- **The output must be identical every time.** The same program, input and seed must produce exactly the same file, byte for byte. So it has:
  - no timestamps or other details of the run
  - seats in the same order as the input file
  - every text value in double quotes, with only `\` and `"` escaped (and any control characters as `\uXXXX`)
  - UTF-8 encoding, with no byte order mark
  - `\n` line endings

  Two people can then compare their results by comparing the SHA-256 fingerprints of their output files.
- **The output never feeds back in.** To check a draw, re-run it from the input and seed, and compare the new output with the published one.

### Still to decide

- How several public random sources are combined into the shared seed. For now, the shared seed is given directly on the command line.
- How Council regions are described. Their draw is of groups above the line, then ungrouped candidates, not of individual candidates. That needs group information that the current input files don't have. Until then, each region is drawn as one list of individual candidates.

## Files

| File | What it is |
| --- | --- |
| `Program.cs` | The command-line program: reads the arguments, runs the draw and writes the output. |
| `Draw.cs` | Seat seeds, reading the input file, and writing the output file. |
| `BallotDrawHelper.cs` | The shuffle (`BallotDrawHelper`), kept as close to the VEC's original as possible. |
| `SeededRandom.cs` | The seeded random number stream (`SeededRandom`): SHA-256 in counter mode, with the bias rule. It also checks that a seed is given. |
| `VerifiableDraw.csproj` | The .NET project file (targets .NET 10, uses the YamlDotNet package to read YAML). |
| `.gitignore` | Keeps build output (`bin/`, `obj/`) out of git. |

## Copyright

`BallotDrawHelper.cs` starts from the VEC's code, so its copyright belongs to its authors and the VEC, as described in [`../VEC_2022/`](../VEC_2022/). Changes made here, and the other files, are covered by this repository's MIT licence.
