# Claude session log

## 2026-12-13

- Reviewed the repo: MIT LICENSE, empty `ReadMe.md` and `SI/ReadMe.md`, two commits.
- Set git's global editor to vim (`git config --global core.editor vim`).
- Added `export EDITOR=vim` and `export VISUAL=vim` to `~/.bashrc`.
- Removed a stray `.wq` from the second commit message and force-pushed to `origin/main` (now `8e3198f`, later rewritten as `56a177b`).
- Spell and grammar check of user-written text on the VM: nothing wrong except shorthand in that commit message ("ci to c"), which the user chose to keep.
- User reserved `SI/` for Claude's state and logs.
- Started `SI/discussions.md`, a cleaned-up log of our conversations.
- Wrote `SI/ReadMe.md` introducing the directory.
- Committed `SI/ReadMe.md`, `SI/log.md` and `SI/discussions.md` as `d13d23f` and pushed to `origin/main`.
- Removed a mention of a personal file from `discussions.md` (repo is public).
- Set git user.email to the GitHub noreply address, rewrote VM commits to use it, removed the personal-file line from history, and force-pushed.
- Rule from Allan: push only when told, never automatically.
- Wrote the top-level `ReadMe.md` describing the project.
- Created `BallotDraw/` with a readme, and listed it in the top-level `ReadMe.md`.
- Verified the ballot draw readme against sources; rewrote it with citations. Linked the Electoral Act from the top-level readme.
- Added the cost position and the verifiable-draw proposal to `BallotDraw/ReadMe.md`.
- Wrote `BallotDraw/SeedSources.md` (random seed sources compared).
- Added the 2022 BMM audit PDF to `BallotDraw/History/` with a provenance readme.
- Replaced Bitcoin mentions in `BallotDraw/ReadMe.md` with links to `SeedSources.md`.
- Transcribed the VEC draw code from the audit into `BallotDraw/Code/VEC_2022/BallotDrawHelper.cs`, with a readme.
- Committed and pushed the project readme, BallotDraw (readme, seed sources, History, Code) and SI logs.
- Recorded the VM and tool versions in `SI/environment.md`.
- Committed and pushed `SI/environment.md` and log updates.
- Added `Setup/install-dotnet.sh` and `Setup/ReadMe.md`; listed `Setup/` in the top-level readme.
- Verified the .NET install; fixed the "already installed" check in `Setup/install-dotnet.sh` (variable clash with /etc/os-release); added .NET to `environment.md`.
- Committed and pushed `Setup/` and log updates.
- Added a runnable .NET project for the VEC code in `BallotDraw/Code/VEC_2022/` (counts 3 to 15).
- Added `BallotDraw/Code/VEC_2022/ReadMe.md`; reduced `Code/ReadMe.md` to an index.
- Committed and pushed the VEC_2022 project, readmes and log updates.
- Created `BallotDraw/Code/VerifiableDraw/` with a readme.
- Copied the VEC_2022 code into `BallotDraw/Code/VerifiableDraw/` as a starting point.
- VerifiableDraw: `GenerateRandomPositions` now takes a seed (SHA-256 counter stream, rejection sampling). Tested and documented.
- Committed VerifiableDraw as two commits (unchanged VEC copy, then seed change) and pushed.
- Added a "why not System.Random" note to the VerifiableDraw readme.
- Committed and pushed the System.Random readme note and log updates.
