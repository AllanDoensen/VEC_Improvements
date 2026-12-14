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
- **Seed sources (2026-12-14):** `Sources/NistBeacon.cs` (first pulse at or after a time; checks output value, chain link, certificate trust and RSA/SHA-512 signature; pulses 1925734–1996050 fail by NIST's own notice), `Sources/BitcoinBlock.cs` (fixed block height, 2 blocks on top, headers' hashes, links and proof of work, two providers: blockstream.info and mempool.space), `Sources/SharedSeed.cs` (input `seed` section, NIST window, SHA-256 combining of "VerifiableDraw seed v1" plus one line per source, evidence written into the output). Commands: `seed nist TIME`, `seed bitcoin HEIGHT`. Decisions by the author: sources named in the input file; hash, not XOR; NIST left out if no valid pulse in its window (default 15 minutes); Bitcoin by fixed height with no window (a time-based rule lets miners steer it); 2 blocks on top; `--seed HEX` kept; `check` keeps time-based warnings, which never make it fail, and looks up the Bitcoin height online.
- **Tests:** xUnit test projects next to each program (`VerifiableDraw.Tests/`, `BuildCandidates.Tests/`), 253 tests, plus 2 live tests that run only with `-- --explicit only`. Saved real NIST pulses and Bitcoin headers in `TestData/nist/` and `TestData/bitcoin/`. `VerifiableDraw.Tests/TestData/` holds test vectors (test seed SHA-256("test seed")). `dotnet test` at the repo root runs everything (`VEC_Improvements.slnx`, `global.json`).

## Open items

1. **Next for seed sources:** a `verify` command that re-checks a published output file's evidence offline (the tests already show the evidence is enough), and perhaps drand as a third source. Perhaps a `seed status` helper for whoever prepares the file.
2. **Council groups.** Region draws are really of groups above the line, then ungrouped candidates. This needs group data (which candidates formed which group, and their order within the group) that the current input files don't have.
3. **Cost evidence.** The cost concern in `BallotDraw/ReadMe.md` has the authors' first-hand account (96 staff, 96 laptops) but no figures yet.
4. **Offered, not yet decided:**
   - Ask the VEC for its 2020 audit (VEC.1007.01).
5. **Rest of the code audit (2026-12-14), not yet fixed:** seed length (any even-length hex is accepted, even `00`); BuildCandidates doesn't insist on 88 districts and 8 regions; BuildCandidates reads every 2026 column into memory although its comment says contact columns aren't read; unguarded crashes and culture-sensitive string comparisons in BuildCandidates; cache files not written atomically; no NuGet lock files; no tests for BuildCandidates' year parsers.
6. **To confirm:** whether s 74(1) of the Electoral Act already allows the proposed method without a law change (needs a legal view).

## Session end, 2026-12-14

All work is committed and pushed. Working tree clean.

## Working rules

- Push only when the author says to push.
- Repo code is C# only. No Python or other languages.
- Don't name the author in the repo: use "the authors" in readmes, "the author" in SI records, and "Author:" as the speaker label in `SI/discussions.md`. Write in the third person.
- The repo is public: no personal details, contact details, local paths or secrets.
- Keep `SI/log.md` (actions) and `SI/discussions.md` (cleaned-up conversation) up to date.
- Verify claims against sources before writing them as fact.
