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
| `BallotDraw/UserDoc/` | Guides for the people who use the verifiable draw: what it is, and how to run and check it. No implementation details. |
| `SI/` | Records kept by the AI assistants on this project, one folder each: `SI/claude/` for Claude, which helped do the work. Others may be added for independent audits. See `SI/ReadMe.md`. |
| `.gitattributes` | Keeps YAML files with `\n` line endings on every system, so their SHA-256 fingerprints match everywhere. |

The code (all C#), and how to build and test it, are described in [`BallotDraw/ReadMe.md`](BallotDraw/ReadMe.md#code-and-tests).

## Status

Early days. The proposals are still being gathered and written up.

## Licence

MIT. See `LICENSE`.
