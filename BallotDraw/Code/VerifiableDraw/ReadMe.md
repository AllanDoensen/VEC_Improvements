# Verifiable draw

Code for the proposed publicly verifiable ballot draw. See the proposal in [`BallotDraw/ReadMe.md`](../../ReadMe.md).

## Status

Started from an exact copy of the VEC's 2022 code in [`../VEC_2022/`](../VEC_2022/), and being changed step by step towards a verifiable draw.

### Changes so far

1. **`GenerateRandomPositions` takes a seed.** It's now `GenerateRandomPositions(int count, byte[] seed)`. All its random numbers come from the seed, so the same count and seed always give the same result. The shuffle itself is unchanged.

Still to do: take a candidate list rather than just a count, and give each election its own order from one shared seed.

## Usage

You need the .NET SDK first: see [`Setup/`](../../../Setup/). Then:

```bash
cd BallotDraw/Code/VerifiableDraw
dotnet run                      # uses the seed "example seed"
dotnet run -- "any seed text"   # uses your own seed
```

It prints the draws for 3 to 15 candidates. The seed text is turned into bytes as UTF-8. Run it twice with the same seed and you get the same output.

## How the seed is used

The method is simple enough to rebuild in any language from this description:

1. **Make a stream of random numbers.** Block *k* of the stream is SHA-256(seed followed by *k*), where *k* counts 0, 1, 2 and so on, written as 8 bytes with the most significant byte first. Each 32-byte block is read as eight 32-bit numbers, most significant byte first.
2. **Turn each number into a choice without bias.** To pick from *m* options, take the next number *v*. If *v* is at or above the largest multiple of *m* that is no more than 2^32, throw it away and take the next one. Otherwise, the choice is *v* mod *m*. This makes every option exactly equally likely.
3. **Shuffle as the VEC does.** Start with 1 to *count*. Repeatedly pick one remaining number with step 2, move it to the result and remove it from the list.

This was checked by writing the method again from scratch in Python, from this description alone: it gave exactly the same output as the C#. Over 60,000 different seeds, all 24 possible orders of 4 candidates came up about equally often (2,422 to 2,600 times each, against an expected 2,500).

### Why not use C#'s built-in `System.Random`?

`System.Random` can be given a seed, but Microsoft doesn't guarantee that the same seed gives the same sequence across major versions of .NET. Its documentation says you shouldn't assume it will. [1] In practice the seeded version has stayed the same so far, but that's a habit, not a promise.

A ballot draw must give the same result for anyone who re-checks it, on any version of .NET or in any other language, possibly years later. So this code uses SHA-256 instead. SHA-256 is a fixed, published standard (FIPS 180-4), it gives the same output everywhere, and it's available in almost every programming language. The rest of the method is a few lines of code in this repository, described above.

[1] Microsoft Learn, [System.Random class](https://learn.microsoft.com/en-us/dotnet/fundamentals/runtime-libraries/system-random).

## Files

| File | What it is |
| --- | --- |
| `BallotDrawHelper.cs` | The draw code (`BallotDrawHelper`), and the seeded random number stream (`SeededRandom`). |
| `Program.cs` | Runs the draw for 3 to 15 candidates with a given seed. |
| `VerifiableDraw.csproj` | The .NET project file (targets .NET 10). |
| `.gitignore` | Keeps build output (`bin/`, `obj/`) out of git. |

## Copyright

`BallotDrawHelper.cs` starts from the VEC's code, so its copyright belongs to its authors and the VEC, as described in [`../VEC_2022/`](../VEC_2022/). Changes made here, and the other files, are covered by this repository's MIT licence.

## What the program must do

Take two inputs:

1. **The candidate list** for an election, in a fixed, published format. See [Input file](#input-file) below.
2. **The seed**, a public random value taken from the sources named in advance. See [`SeedSources.md`](../../SeedSources.md).

From these, produce the ballot order. It must:

- **Give the same result for the same inputs.** Anyone who runs it, on any machine, gets the identical order.
- **Be unbiased.** Every order is equally likely, given a random seed.
- **Be simple and open.** Short enough for parties, candidates and the public to read and check for themselves.
- **Handle every election in one run.** All 96 draws (88 districts and 8 regions) from one seed, with each election getting its own independent order.

## Input file

The candidate lists, in the YAML format described in [`Data/Candidates/`](../../../Data/Candidates/): for each house and seat, the candidates' names and parties, in alphabetical order. The files there for 2018, 2022 and 2026 are examples. The input doesn't include any ballot order, because that's what the draw produces.

The order of candidates in the input matters. The program numbers them in the order it reads them, so everyone checking a draw must start from the identical file. Alphabetical order makes that list easy to produce and check.

## Output file

*Proposed. The code doesn't produce this yet.*

The output gives the ballot order for every seat, and records everything needed to re-run the draw and get the same answer. It's YAML, shaped like the input:

```yaml
# Ballot draw result: 2026 Victorian state election.
# Anyone can check this by running the same program on the same
# input with the same seed.
draw:
  program: "VerifiableDraw"
  version: "e9c263c"                 # git commit of the code used
  input:
    file: "candidates_2026.yaml"
    sha256: "3f9a...c21e"            # fingerprint of the exact input file
  seed:
    sources:
      - name: "drand quicknet"
        round: 21837465
        value: "a83f...09bd"
      - name: "Bitcoin block"
        height: 925114
        hash: "0000...7e41"
    combined: "5d2c...ae90"
assembly:
  "Albert Park District":
    seed: "91be...4f07"              # this seat's own seed
    ballot:
      - position: 1
        name: "KING, Adrian William"
      - position: 2
        name: "COOK, Andrew"
        party: "Liberal Party of Australia - Victorian Division"
      - position: 3
        name: "DRAGWIDGE, Georgie"
      ...
council:
  "Eastern Victoria Region":
    ...
```

The values shown are placeholders. The program fills in the real ones.

### What each part is for

| Part | Why it's there |
| --- | --- |
| `draw.program`, `draw.version` | A draw can only be re-checked with the exact same code. The git commit identifies that code permanently. |
| `draw.input.sha256` | The SHA-256 fingerprint of the input file proves which candidate list was used. Changing even one character of the input changes the fingerprint. |
| `draw.seed.sources` | Each public random value used, and where it came from, so anyone can look it up and confirm it. |
| `draw.seed.combined` | The single seed made from all the sources. |
| `seed` for each seat | The seat's own seed, made from the combined seed and the seat's house and name, for example SHA-256(combined seed + "Assembly" + "Albert Park District"). Each seat gets an independent draw, and one seat can be re-checked without re-running all 96. |
| `ballot` | The result: candidates in ballot paper order, with their `position` (1 = top). `party` is left out for candidates with no party, as in the input. |

### Rules

- **The output must be identical every time.** The same program, input and seed must produce exactly the same file, byte for byte. That means:
  - no timestamps or other details of the run
  - seats in alphabetical order
  - every text value in double quotes
  - UTF-8 encoding
  - `\n` line endings

  Then two people can compare their results by comparing the SHA-256 fingerprints of their output files.
- **The output never feeds back in.** To check a draw, re-run it from the input and seed, and compare the new output with the published one.

### Still to decide

- Exactly how the seed sources are combined, and exactly how each seat's seed is made, including how the text and bytes are joined so there's no ambiguity.
- How Council regions are described. Their draw is of groups above the line, then ungrouped candidates, not of individual candidates. That needs group information that the current input files don't have.
