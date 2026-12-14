# VEC ballot draw code (2022)

The VEC's ballot draw code, as reviewed in the 2022 audit, with a small project to run it. Kept for historical reference. It isn't expected to change.

## Where it came from

`BallotDrawHelper.cs` is transcribed from Appendix A of BMM Australia's *Ballot Draw Review* (VEC.1009.01), 18 July 2022. A copy of the report is in [`../../History/`](../../History/). The report says the source code was given to BMM on 27 June 2022. The VEC says it certified that the software hadn't changed for the 2026 election.

The code is word-for-word as printed in the report. Only the indentation has been tidied, because text copied out of a PDF doesn't keep exact spacing.

The VEC also publishes this code itself, as a plain text file linked as "View the software component" from its [Become a state election candidate](https://www.vec.vic.gov.au/candidates-and-parties/become-a-state-election-candidate) page, at <https://vec.vic.gov.au/files/ballot-draw-helper>. The published file was compared with the copy here on 14 December 2026. They're identical apart from spacing, line endings (the VEC's file uses Windows line endings) and a byte order mark at the start of the VEC's file. So the code transcribed from the audit is the same as the code the VEC publishes.

| | |
| --- | --- |
| Published file | <https://vec.vic.gov.au/files/ballot-draw-helper> |
| Checked | 14 December 2026 |
| SHA-256 of the published file | `9b78afc2ee656991e7c7cfc0df42bb96dee67c30b84e3225d4af6b31bd03614f` |

The published file has no date or version number, so it doesn't show by itself which version of the software ran at a given election.

## What it does

`GenerateRandomPositions(count)` returns the numbers 1 to `count` in a random order. It starts with the list 1 to `count`, and repeatedly picks one remaining number at random (using .NET's `RandomNumberGenerator.GetInt32`), moves it to the result and removes it from the list, until none are left. This is a standard unbiased shuffle.

## Why it matters

- **No seed is used.** `RandomNumberGenerator` takes its randomness from the operating system. Nothing is passed in, nothing is recorded and nothing is published. So running the same draw again gives a different result, and nobody can check afterwards that a particular result came from this code.
- **This is only part of the system.** It's the core shuffle. The report doesn't include the code that calls it, matches the numbers to candidates, or displays the result, so those parts weren't covered by this review.

## Usage

You need the .NET SDK first: see [`Setup/`](../../../Setup/). Then:

```bash
cd BallotDraw/Code/VEC_2022
dotnet run
```

This runs the VEC's code, unchanged, for draws of 3 to 15 candidates and prints each result. Example output (different every time):

```
 3 candidates: 2, 1, 3
 4 candidates: 4, 3, 2, 1
 ...
15 candidates: 4, 8, 5, 9, 11, 14, 2, 3, 6, 10, 12, 1, 7, 15, 13
```

Each line is the list returned by `GenerateRandomPositions`. Because the report doesn't include the code that uses this list, it doesn't show whether the VEC reads it as "candidate *i* goes to this position" or "position *i* gets this candidate". Either way, the order is equally random.

## Files

| File | What it is |
| --- | --- |
| `BallotDrawHelper.cs` | The VEC's code, from the audit. |
| `Program.cs` | Runs it for 3 to 15 candidates. Written for this repository. |
| `VEC_2022.csproj` | The .NET project file (targets .NET 10). |
| `.gitignore` | Keeps build output (`bin/`, `obj/`) out of git. |

## Copyright

Copyright in `BallotDrawHelper.cs` belongs to its authors and the VEC. It's included for reference and isn't covered by this repository's MIT licence. `Program.cs` and the project file were written for this repository and are covered by it.
