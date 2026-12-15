# VerifiableDraw tests

Tests for [`VerifiableDraw`](../), using xUnit.

## Running the tests

Run tests from `BallotDraw/`: its `global.json` tells `dotnet test` which test runner to use, and without it (for example, from the top of the repository) `dotnet test` gives an error. In `BallotDraw/`, `dotnet test` runs every test in the repository, using `BallotDraw.slnx`. To run only these:

```bash
cd BallotDraw
dotnet test --project Code/VerifiableDraw/Tests
```

## Unit tests

| File | What it tests |
| --- | --- |
| `SeededRandomTests.cs` | The seeded random number stream. Its first numbers for the test seed match values worked out separately with `sha256sum`, including across a block boundary. Numbers that would favour small values are thrown away. Results are always in range, the same seed gives the same numbers, and bad arguments are rejected. |
| `BallotDrawHelperTests.cs` | The shuffle. Its order for 5 candidates and the test seed matches one worked out by hand. Every position is used exactly once, the same seed gives the same order, and bad arguments are rejected. Over 24,000 seeds, all 24 orders of 4 candidates come up about equally often. |
| `DrawTests.cs` | Seat seeds (checked against `sha256sum`), the ballot order for a seat, seed checking, and quoting. |
| `InputCheckTests.cs` | Every input check: each kind of mistake gives the right error on the right line, a good file gives none, and the same name with different parties gives a note. |
| `CandidateOrderTests.cs` | The candidate order rule, including case, accents, ties and code point order. The candidate files in `BallotDraw/Data/Candidates/` are in this order and pass every check. |
| `CliTests.cs` | The `check` and `draw` commands: exit codes, messages, refusing a file that isn't the published one, and bad arguments, files and output paths. |
| `VerifyTests.cs` | The `verify` command, on outputs drawn from the saved pulses, headers, round and blocks: with all four sources, a NIST source left out, an invalid pulse skipped, and a seed given directly. Every kind of change is caught: to a value, its evidence (NIST pulses, Bitcoin headers, drand round and signature, Ethereum header fields), the hashed text, the combined seed, a seat seed or a ballot, a different input file, a seed given directly when the input names sources, another method, Windows line endings, a byte order mark, and files that aren't outputs. Also the command's arguments and `--input-sha256`. |
| `TestVectorTests.cs` | Runs every input in `TestData/` and checks the result matches the expected file. Also checks that one seat drawn on its own matches the same seat in the full draw. |
| `RegionTests.cs` | Council regions: reading groups and ungrouped candidates, every region check (group order, groups without a name, a name or candidate used twice, a region listing plain candidates), the two seeds (checked against `sha256sum`), the group and ungrouped draws for a test seed (worked out separately), group letters past Z, the output, and the real 2026 Eastern Victoria Region with its joint Liberal / The Nationals group and its group without a name. |
| `NistBeaconTests.cs` | The NIST Randomness Beacon module, using two real consecutive pulses and NIST's certificate saved in `TestData/nist/`, and a fake server. Covers choosing the first pulse at or after a time, time zones, and refusing a wrong pulse, a broken chain, a changed pulse, and a wrong or untrusted certificate. One more test talks to NIST's real beacon; it only runs when asked (below). |
| `SharedSeedTests.cs` | The input file's `seed` section and its checks (a time and window for NIST, a height and no window for Bitcoin), `check`'s warnings (including offline), NIST's window (using the first valid pulse, skipping an invalid one, being left out, and waiting while the window is open), combining the values into the shared seed, the evidence in the output (rebuilt from the output file and checked without any website), and `draw` and `check` with seed sources. Uses the saved pulses and headers and fake servers. |
| `BitcoinBlockTests.cs` | The Bitcoin module, using 20 real consecutive block headers saved in `TestData/bitcoin/` and two fake providers. Covers header decoding, proof of work, getting the block at a height, a block not yet mined, too few blocks on top, and refusing a header that doesn't match, blocks that don't link (even when both providers agree), an easy target, and providers that disagree. One more test talks to the real providers; it only runs when asked (below). |
| `DrandTests.cs` | The drand module, using two real quicknet rounds saved in `TestData/drand/` and fake relays. Covers working out the round for a time, the BLS signature check (a changed signature, or one for a different round, fails), the randomness check, a round not out yet, falling back to another relay, and a relay giving a forged value or the wrong round. |
| `EthereumTests.cs` | The Ethereum module, using five real consecutive blocks saved in `TestData/ethereum/` and two fake providers. Covers Keccak-256 and RLP against known values, recomputing real block hashes, refusing unknown header fields, choosing the first block at or after the time (including a block exactly at it), waiting for finality, and refusing changed blocks, broken links, a provider that's behind, providers that disagree, and a provider that changes its answers during the search. |
| `TestFiles.cs` | The test seed and the locations of the test files, shared by the tests. |

The known answers in the tests were worked out without the program, so they check that the code does what [`../ReadMe.md`](../ReadMe.md) says, not just that it does the same as last time. If the program's code changes but these tests still pass, the draw method is unchanged.

The tests that talk to NIST's real beacon and the real Bitcoin, drand and Ethereum providers are left out of normal runs, because they need the internet. To run them, from `BallotDraw/`:

```bash
dotnet test --project Code/VerifiableDraw/Tests -- --explicit only
```

## Test data

[`TestData/`](TestData/) holds known inputs and the results the program must give for them. They're test vectors: anyone who builds or rewrites the draw can check that they get exactly these results.

All the expected results use the same test seed:

```
235be5ab8ea6a27a89e1b5c8b98a53eac4a791f3263c173420aba8dea3283363
```

That's the SHA-256 of the text `test seed`, so anyone can recreate it with `printf 'test seed' | sha256sum`. It isn't a real public random value: it's only for testing.

| Input | Expected result | What it tests |
| --- | --- | --- |
| `TestData/input/candidates_2018_AlbertPark.yaml` | `TestData/expected/candidates_2018_AlbertPark.result.yaml` | One seat on its own. Its seed and ballot must match Albert Park District in the full 2018 result. |
| `TestData/input/candidates_2018_Altona.yaml` | `TestData/expected/candidates_2018_Altona.result.yaml` | The same, for Altona District. |
| `BallotDraw/Data/Candidates/candidates_2018.yaml` | `TestData/expected/candidates_2018.result.yaml` | A full draw: 96 seats, 887 candidates. |
| `BallotDraw/Data/Candidates/candidates_2022.yaml` | `TestData/expected/candidates_2022.result.yaml` | A full draw: 96 seats, 1,196 candidates. |
| `BallotDraw/Data/Candidates/candidates_2026.yaml` | `TestData/expected/candidates_2026.result.yaml` | A full draw: 96 seats, 1,037 candidates. |

The single-seat inputs were made by hand by copying one seat from the 2018 file. They show that a party can draw or check just the seats it cares about: a seat's result depends only on the shared seed, the house, the seat name and its candidates, not on any other seat.

The full-draw results were also produced by a separate implementation of the method, written from the description in [`../ReadMe.md`](../ReadMe.md), and every seat matched, districts and regions alike.

### Comparing results

Compare everything except the `version:` line. It records the git commit the program was built from, so it changes with every commit even when the draw doesn't. Everything else must match exactly, byte for byte.

The full-draw inputs live in `BallotDraw/Data/Candidates/`. If those files are ever rebuilt and change, their expected results here must be regenerated, and the change explained.

### Regenerating the expected results

Only do this when the inputs change on purpose. A change to the code must never need new expected results, because that would mean the draw method itself had changed. From the repository root:

```bash
SEED=$(printf 'test seed' | sha256sum | cut -d' ' -f1)
T=BallotDraw/Code/VerifiableDraw/Tests/TestData
for i in $T/input/*.yaml BallotDraw/Data/Candidates/candidates_20{18,22,26}.yaml; do
  dotnet run --project BallotDraw/Code/VerifiableDraw -- draw "$i" "$T/expected/$(basename "$i" .yaml).result.yaml" --seed "$SEED"
done
```
