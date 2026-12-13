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

1. **The candidate list** for an election, in a fixed, published format.
2. **The seed**, a public random value taken from the sources named in advance. See [`SeedSources.md`](../../SeedSources.md).

From these, produce the ballot order. It must:

- **Give the same result for the same inputs.** Anyone who runs it, on any machine, gets the identical order.
- **Be unbiased.** Every order is equally likely, given a random seed.
- **Be simple and open.** Short enough for parties, candidates and the public to read and check for themselves.
- **Handle every election in one run.** All 96 draws (88 districts and 8 regions) from one seed, with each election getting its own independent order.
