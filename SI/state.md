# State

Where the work stands, for picking up in the next session. Updated at the end of each session.

## Last updated: 2026-12-14

## Done

- **Project readme:** purpose (improving VEC processes and electoral law, from the authors' experience of the 2026 election), goals, scope, layout.
- **`BallotDraw/`:** the issue (not provably fair, costly), the verifiable-draw proposal, open questions, and sources. `SeedSources.md` compares nine public random sources.
- **`BallotDraw/History/`:** the VEC's 2022 audit (BMM, VEC.1009.01), with its fingerprint.
- **`BallotDraw/Code/VEC_2022/`:** the VEC's draw code from the audit, runnable. Kept unchanged for the record. The VEC also publishes the code at vec.vic.gov.au/files/ballot-draw-helper; it matches (checked 2026-12-14, SHA-256 recorded in the readme). The readme notes that the audited service ran on .NET Core 3.1 (unsupported since 13 Dec 2022), as a question for the VEC.
- **`BallotDraw/Code/VerifiableDraw/`:** a working draw program. It reads a YAML input file and a shared seed (hex), makes a seed for each seat (SHA-256 of "VerifiableDraw v1", the seed, the house and the seat name, one per line), shuffles each seat, and writes a YAML output file. It was verified against an independent Python version: the output was byte-identical for 2018, 2022 and 2026.
- **`Data/Candidates/`:** candidates for 2018, 2022 and 2026. YAML files are the draw input (alphabetical, no ballot order). CSV files are the record (with the actual ballot position). `BuildCandidates/` (C#) rebuilds both from the VEC's data.
- **`Setup/install-dotnet.sh`:** installs .NET on Ubuntu.
- **Input checks:** `VerifiableDraw check INPUT` (before the seed, prints the SHA-256 to publish) and `draw INPUT [OUT] [--seed HEX] [--input-sha256 HEX]` (same checks, refuses any other file). Strict keys, double-quoted text, tidy NFC text, seat suffixes, candidate order (rule in `CandidateOrder.cs`, shared with BuildCandidates), duplicates (same name allowed only with different parties, as a note). `.gitattributes` keeps YAML at LF.
- **Code audit (2026-12-14):** finding 1 (input order) and the input-file crashes fixed by the input checks. The rest are listed under open items.
- **Fact-check of the docs (2026-12-14):** claims checked against online sources; fixes made for ballot-order wording in `Data/ReadMe.md`, drand nodes vs members, TattsLotto, Inmetro, third person throughout, and the sort key for characters above U+FFFF. The author chose to leave two: "draws held at the same time" (the VEC page says "the same afternoon") and the vague Random UChile/CACM reference.
- **Tests:** xUnit test projects next to each program (`VerifiableDraw.Tests/`, `BuildCandidates.Tests/`), 164 tests. `VerifiableDraw.Tests/TestData/` holds test vectors (test seed SHA-256("test seed")). `dotnet test` at the repo root runs everything (`VEC_Improvements.slnx`, `global.json`).

## Open items

1. **Seed sources (done 2026-12-14):** NIST (by time, with a window, default 15 minutes) and Bitcoin (by fixed block height, 2 blocks on top, no window) in the input file's `seed` section; SHA-256 combining; evidence in the output; `check` warns (never fails) about values that may already be public. Next: a `verify` command that re-checks an output file's evidence offline, and perhaps drand.
2. **Council groups.** Region draws are really of groups above the line, then ungrouped candidates. This needs group data (which candidates formed which group, and their order within the group) that the current input files don't have.
3. **Cost evidence.** The cost concern in `BallotDraw/ReadMe.md` has the authors' first-hand account (96 staff, 96 laptops) but no figures yet.
4. **Offered, not yet decided:**
   - Ask the VEC for its 2020 audit (VEC.1007.01).
5. **Rest of the code audit (2026-12-14), not yet fixed:** seed length (any even-length hex is accepted, even `00`); BuildCandidates doesn't insist on 88 districts and 8 regions; BuildCandidates reads every 2026 column into memory although its comment says contact columns aren't read; unguarded crashes and culture-sensitive string comparisons in BuildCandidates; cache files not written atomically; no NuGet lock files; no tests for BuildCandidates' year parsers.
6. **Done:** the input file now names the seed sources and times, so the published SHA-256 fixes them.
7. **To confirm:** whether s 74(1) of the Electoral Act already allows the proposed method without a law change (needs a legal view).

## Session end, 2026-12-14

All work is committed and pushed. Working tree clean.

## Working rules

- Push only when the author says to push.
- Repo code is C# only. No Python or other languages.
- Don't name the author in the repo: use "the authors" in readmes, "the author" in SI records, and "Author:" as the speaker label in `SI/discussions.md`. Write in the third person.
- The repo is public: no personal details, contact details, local paths or secrets.
- Keep `SI/log.md` (actions) and `SI/discussions.md` (cleaned-up conversation) up to date.
- Verify claims against sources before writing them as fact.
