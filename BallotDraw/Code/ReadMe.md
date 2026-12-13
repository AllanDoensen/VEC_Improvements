# Code

Source code related to the ballot draw.

## `VEC_2022/BallotDrawHelper.cs`

The VEC's ballot draw code, as reviewed in the 2022 audit. It's transcribed from Appendix A of BMM Australia's *Ballot Draw Review* (VEC.1009.01), 18 July 2022. See [`../History/`](../History/). The report says this source code was given to BMM on 27 June 2022. The VEC says it certified that the software hadn't changed for the 2026 election.

The code is word-for-word as printed in the report. Only the indentation has been tidied, because text copied out of a PDF doesn't keep exact spacing.

### What it does

`GenerateRandomPositions(count)` returns the numbers 1 to `count` in a random order. It starts with the list 1 to `count`, and repeatedly picks one remaining number at random (using .NET's `RandomNumberGenerator.GetInt32`), moves it to the result and removes it from the list, until none are left. This is a standard unbiased shuffle.

### Why it matters here

- **No seed is used.** `RandomNumberGenerator` takes its randomness from the operating system. Nothing is passed in, nothing is recorded and nothing is published. So running the same draw again gives a different result, and nobody can check afterwards that a particular result came from this code.
- **This is only part of the system.** It's the core shuffle. The report doesn't include the code that calls it, matches the numbers to candidates, or displays the result, so those parts weren't covered by this review.

Copyright in this code belongs to its authors and the VEC. It's included here for reference and isn't covered by this repository's MIT licence.
