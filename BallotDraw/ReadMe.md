# Ballot draw

Proposals to improve how the order of candidates on Victorian ballot papers is decided.

## The issue

After nominations close for each election, the order of names on the ballot paper is decided by lot. The *Electoral Act 2002* (Vic) s 74(1) requires the election manager to:

> determine the order of names of candidates or groups of candidates on ballot-papers to be used in an election by drawing the names of the candidates or groups of candidates by lot in a manner determined by the Commission, either manually or by computer. [4]

The VEC uses a computerised random draw. Each Legislative Assembly district has a single draw. Each Legislative Council region has a draw in two parts: the order of groups above the line, then the order of ungrouped candidates. The draws are public events that anyone can attend. A manual draw with numbered balls from a lottery barrel is kept as a fallback. [1]

Ballot position matters. In Australian federal elections from 1984 to 2004, being listed first raised a candidate's primary vote by about one percentage point on average, and by proportionally more for minor-party and independent candidates. [2] Because of that, the draw needs to be fair, and it needs to be seen to be fair.

## Concerns

### 1. It isn't provably fair

The VEC's draw software was independently audited in 2022. The audit found that its random number generator and shuffle produce uniformly random results. [3] For the 2026 election, the VEC certified that the software hadn't changed since then. [1]

That audit shows that the software, as reviewed, was fit for purpose. It doesn't let anyone check a particular draw. The software takes its randomness from the server's own secure random number generator, "with no user managed seeding involved". [3] No seed or other input is published, so a draw can't be reproduced or checked afterwards. Candidates and observers who attend see a result appear, and must trust that the audited software was the code that actually ran and that nothing else influenced it.

### 2. It is costly

A state election has 96 separate ballot draws: one for each of the 88 Legislative Assembly districts and one for each of the 8 Legislative Council regions. [5] They are held at the same time. [1] From the authors' experience of the 2026 election, that takes 96 VEC staff with 96 laptops, each running the draw software as a public event in a different place.

Cost figures and their sources are still to be gathered.

## Proposal: a publicly verifiable draw

Replace the 96 separate public draws with one open method that anyone can check:

1. **Publish the software.** A small, open-source program takes the list of candidates (or groups) for an election and a random seed, and produces the ballot order. The same inputs always give the same order.
2. **Fix the seed source in advance.** Before nominations close, announce where the seed will come from: a public random value that nobody can know ahead of time. There are many possible sources, and they can be combined. See [SeedSources.md](SeedSources.md).
3. **Publish the inputs.** When nominations close, publish the candidate lists for every election in a fixed format.
4. **Run the draw.** Once the seed is available, anyone can run the software on the published inputs. The VEC, every party, every candidate and any member of the public will get the same result.

This makes the draw provably fair: nobody can know or choose the seed before the candidate lists are fixed, and anyone can confirm the result. It also cuts cost, because there's no longer any need to run 96 public draws in 96 places at once.

### Open questions

- **Choice of seed source.** Each possible source has its own strengths and weaknesses. [SeedSources.md](SeedSources.md) compares them.
- **Timing.** Section 74(1) requires the draw "as soon as practicable after noon on the final nomination day". [4] The seed must become available after the candidate lists are fixed, and soon enough to meet that requirement.
- **Does the law need to change?** Section 74(1) already allows a draw "by lot in a manner determined by the Commission, either manually or by computer". [4] This method may fit within that wording. If so, the VEC could adopt it without new legislation. Legal advice would settle this.

## What this directory will cover

- The current process and the law in more detail.
- What the current draw costs, and where those costs come from.
- The proposed method in full, including the software, the seed source and a worked example.
- Answers to the open questions above.

## Code and tests

All code is C#. It needs the .NET 10 SDK (see [`Setup/`](Setup/)). From this directory:

```bash
dotnet build      # build every project
dotnet test       # run every test
```

| Path | What it is |
| --- | --- |
| [`Code/`](Code/) | The VEC's 2022 draw code, and the proposed verifiable draw program with its tests. |
| [`Data/`](Data/) | Data used by the code, such as candidate lists from past elections, and the program that builds them. |
| [`History/`](History/) | The VEC's 2022 audit of its draw. |
| [`Setup/`](Setup/) | Scripts to set up a machine to build and run the code, such as installing .NET. |
| [`UserDoc/`](UserDoc/) | Guides for the people who use the verifiable draw, starting with [the overview](UserDoc/01-Overview.md). |
| `BallotDraw.slnx` | The .NET solution: lists every C# project, so one command builds or tests them all. |
| `global.json` | .NET settings: tells `dotnet test` to use the Microsoft Testing Platform runner. It applies to commands run in this directory or below, so run tests from here. |

The tests use xUnit. Each program's tests are a project of their own in a `Tests/` folder inside the program's folder, named after it with `.Tests` on the end. The program's project file leaves `Tests/` out of its own build.

## Status

Early. The background and the fairness concern are sourced. The cost concern is based on the authors' experience and still needs figures. The proposal is outlined but not yet worked through.

## Sources

1. Victorian Electoral Commission, [Become a state election candidate](https://www.vec.vic.gov.au/candidates-and-parties/become-a-state-election-candidate), section "Ballot paper order". Read 13 December 2026.
2. Amy King and Andrew Leigh, "Are Ballot Order Effects Heterogeneous?", *Social Science Quarterly* 90(1), 2009, pp. 71–87. [ANU record](https://researchportalplus.anu.edu.au/en/publications/are-ballot-order-effects-heterogeneous/).
3. BMM Australia, *Ballot Draw Review* (VEC.1009.01), 18 July 2022, prepared for the VEC. Linked as "Download the audit report" from source 1. A copy is kept in [History/](History/).
4. [*Electoral Act 2002* (Vic)](https://www.legislation.vic.gov.au/in-force/acts/electoral-act-2002), authorised version 071, incorporating amendments as at 19 August 2026, s 74.
5. Victorian Electoral Commission, [State districts](https://vec.vic.gov.au/electoral-boundaries/state-districts) and [State regions](https://vec.vic.gov.au/electoral-boundaries/state-regions). Read 13 December 2026.
