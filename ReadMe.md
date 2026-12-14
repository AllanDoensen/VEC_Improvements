# VEC Improvements

Proposed improvements to the processes of the Victorian Electoral Commission (VEC) and to the legislation that governs Victorian elections.

## Background

These ideas come from the authors' own experience as candidates at the 2018 and 2026 Victorian state elections, and from discussions with many other people who have been candidates, or volunteers for political parties. This project is a place to collect what they saw and turn it into practical, constructive proposals.

## Goals

- Record problems and gaps that came up in practice, with enough detail that each can be understood and checked.
- Propose specific improvements, both to how the VEC runs elections and to the law it works under (mainly the [*Electoral Act 2002* (Vic)](https://www.legislation.vic.gov.au/in-force/acts/electoral-act-2002)).
- Present the proposals clearly enough to share with the VEC, members of Parliament and anyone else who can act on them.

## Scope

- **Process:** how the VEC plans and runs elections, and how it works with the people involved in them.
- **Legislation:** changes to Victorian electoral law that would support those improvements or fix problems found in practice.

## Repository layout

| Path | What it is |
| --- | --- |
| `ReadMe.md` | This overview. |
| `BallotDraw/` | The ballot draw that sets candidate order on ballot papers: why it isn't provably fair, what it costs, and better alternatives. |
| `BallotDraw/Code/` | The VEC's 2022 draw code, and the proposed verifiable draw program with its tests. |
| `BallotDraw/Data/` | Data used by the ballot draw work, such as candidate lists from past elections. |
| `BallotDraw/History/` | The VEC's 2022 audit of its draw. |
| `BallotDraw/Setup/` | Scripts to set up a machine to reproduce this work, such as installing .NET. |
| `BallotDraw/BallotDraw.slnx` | The .NET solution: lists every C# project, so one command builds or tests them all. |
| `BallotDraw/global.json` | .NET settings: tells `dotnet test` to use the Microsoft Testing Platform runner. It applies to commands run in `BallotDraw/` or below, so run tests from there. |
| `SI/` | Records kept by the AI assistants on this project, one folder each: `SI/claude/` for Claude, which helped do the work. Others may be added for independent audits. See `SI/ReadMe.md`. |
| `.gitattributes` | Keeps YAML files with `\n` line endings on every system, so their SHA-256 fingerprints match everywhere. |

## Code and tests

All code is C#. It needs the .NET 10 SDK (see `BallotDraw/Setup/`). From `BallotDraw/`:

```bash
dotnet build      # build every project
dotnet test       # run every test
```

The tests use xUnit. Each program's tests are a project of their own in a `Tests/` folder inside the program's folder, named after it with `.Tests` on the end. The program's project file leaves `Tests/` out of its own build.

## Status

Early days. The proposals are still being gathered and written up.

## Licence

MIT. See `LICENSE`.
