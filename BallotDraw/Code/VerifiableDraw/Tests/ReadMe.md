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
| `TextTests.cs` | The text rules: tidying (spaces, NFC) and every kind of text refused (tabs, line breaks, control characters, unusual spaces, invisible formatting characters, broken UTF-16), the sort key (case, accents, ligatures), guide 04's sort order examples, code point order above U+FFFF, and quoting. |
| `DrawRequestTests.cs` | Reading a draw request: a good request gives its draws, entries and sources in the fixed order, tidied; both ways of writing a draw, and notes; Melbourne times converted with this computer's time zone data, including standard and daylight saving time; the NIST window's default; Windows line endings and a byte order mark; the order the request is written in making no difference. Every kind of mistake is reported on its line: missing, repeated and unknown sections and labels, values on more than one line or needing quotes, bad times (including the hours skipped and repeated when the clocks change), windows and block numbers, entries or draw names that differ only in capitals or accents, and draws with no entries. |
| `PublishedDrawFileTests.cs` | The published draw file: the Nepean request gives the example file byte for byte, with the fingerprint in guide 04; it reads back exactly; notes. Anything but the exact form is refused: untidy, duplicate, unsorted or unquoted entries, a changed draw name or draw seed, a time written another way, a missing or bad window, an unknown or repeated source, another method, other header lines, line endings, a byte order mark, and files that aren't published draw files. |
| `DrawTests.cs` | Draw seeds and each draw's own seed (checked against `sha256sum`, as the guides show), the Nepean order in guide 05, every entry used once, a draw of one entry, and the fingerprint file's form. |
| `SharedSeedTests.cs` | NIST's window (using the first valid pulse, skipping an invalid one, being left out, and waiting while the window is open), combining the values into the seed, and publishing and drawing with the saved pulses, headers, rounds and blocks and fake servers: the seed and sources in the draw result (a NIST source left out included), each draw's seed and order, the evidence (rebuilt from the draw result and checked without any website) for all four sources, waiting for a source that isn't ready, and `check`'s list of sources and its warnings (including offline). |
| `VerifyTests.cs` | `verify`, on the Nepean example (drawn from the real seed sources) and on results drawn from the saved data: with all four sources, a NIST source left out, an invalid pulse skipped, and another version. Every kind of change is caught: to a value, its evidence (NIST pulses, Bitcoin headers, drand round and signature, Ethereum header fields), the hashed text, the seed, a draw seed or a draw's seed, an order, the published draw file's fingerprint, a different or changed published draw file, a source left out or out of order, another method, Windows line endings, a byte order mark, and files that aren't draw results. Also the command's arguments and `--fingerprint`. |
| `CliTests.cs` | The `check`, `publish` and `draw` commands: what `check` lists, every problem with its line, the files `publish` and `draw` write and their fingerprint files, how they're named, never replacing a file, refusing a published draw file that isn't the published one or doesn't hold up, and bad arguments, options and files. |
| `NistBeaconTests.cs` | The NIST Randomness Beacon module, using two real consecutive pulses and NIST's certificate saved in `TestData/nist/`, and a fake server. Its issuers (DigiCert's intermediate and root) are saved in `TestData/nist/issuers.pem`. Covers checking NIST's certificate against the chain in the evidence (the saved chain passes; a chain missing its root, out of order, with extra certificates, to another root, or at a time before the certificate was issued, fails), choosing the first pulse at or after a time, time zones, and refusing a wrong pulse, a broken chain, a changed pulse, and a wrong or untrusted certificate. One more test talks to NIST's real beacon; it only runs when asked (below). |
| `BitcoinBlockTests.cs` | The Bitcoin module, using 20 real consecutive block headers saved in `TestData/bitcoin/` and two fake providers. Covers header decoding, proof of work, getting the block at a height, a block not yet mined, too few blocks on top, and refusing a header that doesn't match, blocks that don't link (even when both providers agree), an easy target, and providers that disagree. One more test talks to the real providers; it only runs when asked (below). |
| `DrandTests.cs` | The drand module, using two real quicknet rounds saved in `TestData/drand/` and fake relays. Covers working out the round for a time, the BLS signature check (a changed signature, or one for a different round, fails), the randomness check, a round not out yet, falling back to another relay, and a relay giving a forged value or the wrong round. |
| `EthereumTests.cs` | The Ethereum module, using five real consecutive blocks saved in `TestData/ethereum/` and two fake providers. Covers Keccak-256 and RLP against known values, recomputing real block hashes, refusing unknown header fields, choosing the first block at or after the time (including a block exactly at it), waiting for finality, and refusing changed blocks, broken links, a provider that's behind, providers that disagree, and a provider that changes its answers during the search. |
| `ManualDrawTests.cs` | The public manual draw: numbers written one way however they're typed, and anything but whole numbers separated by commas refused; naming it in a draw request with its form, and the mistakes (no form, a form with no manual draw, a bad time); `check` listing it with no timing warning; the numbers hashed into the seed and recorded, last after the other sources; `draw` stopping without good numbers, and refusing numbers when no manual draw is named; `verify` checking how the numbers are written and saying it can't show they were drawn, and catching changed numbers or a changed form. |
| `ElectionTests.cs` | Full state elections, 2018, 2022 and 2026: publishing each draw request in `BallotDraw/Data/Candidates` gives the published draw file byte for byte, the fingerprint files are right, each draw result verifies with its seed (with the real check of NIST's certificate for 2026), the 2018 and 2022 results record their manual draw's numbers and no internet source, and a changed order is caught. |
| `TestFiles.cs` | The test seed, the Nepean example version, and the locations of the test files, shared by the tests. |

The known answers in the unit tests were worked out without the program, so they check that the code does what [`../ReadMe.md`](../ReadMe.md) says, not just that it does the same as last time. The Nepean example files (below) were made by the program; their draw seed, seed and draw's seed were checked separately with `sha256sum`. If the program's code changes but these tests still pass, the draw method is unchanged.

The tests that talk to NIST's real beacon and the real Bitcoin, drand and Ethereum providers are left out of normal runs, because they need the internet. To run them, from `BallotDraw/`:

```bash
dotnet test --project Code/VerifiableDraw/Tests -- --explicit only
```

## Test data

[`TestData/`](TestData/) holds saved data from the seed sources (`nist/`, `bitcoin/`, `drand/`, `ethereum/`), used by the fake servers, and one complete example draw, in [`TestData/nepean-2026/`](TestData/nepean-2026/):

| File | What it is |
| --- | --- |
| `nepean-2026.request.yaml` | The draw request for the 2026 Nepean District by-election: Appendix C of the [style guide](../../../UserDoc/03-Style-guide.md). The seed sources are illustrative. |
| `nepean-2026.draw.yaml`, `.sha256` | The published draw file made from it, and its fingerprint file: the example in [guide 04](../../../UserDoc/04-The-published-draw-file.md). |
| `nepean-2026.result.yaml`, `.sha256` | The draw result, and its fingerprint file: the example in [guide 05](../../../UserDoc/05-The-draw-result.md). |

`TestData/state-2018/`, `state-2022/` and `state-2026/` hold the same for three whole state elections: the published draw file made from each year's draw request in [`Data/Candidates`](../../../Data/Candidates/), the draw result, and their fingerprint files. They were made the same way as the Nepean files (below), with `publish` given the draw request in `Data/Candidates` and the output name `state-YEAR/candidates_YEAR.draw.yaml`.

| Year | Draws | Seed source | Seed |
| --- | --- | --- | --- |
| 2018 | 100 | Public manual draw, numbers `12, 31, 7, 25, 3, 38, 19, 6, 33, 21` | `c8e377796c65192f1692e0eccefb49f645713c1662ca8e228f803c7d0e786251` |
| 2022 | 101 | Public manual draw, numbers `27, 4, 15, 36, 9, 22, 1, 30, 18, 11` | `542012cd1ebd4e16e6bf4f3aa1f2938fae7c4f1f3ee4e5e144d7ec1451b2780b` |
| 2026 | 101 | The real NIST, Bitcoin, drand and Ethereum values | `7cb3f649165843e5f5a0469542f0dc076892410000f3107d14085312b8d87d4d` |

The manual draws' numbers were made up for the example, and given to `draw` with `--manual`. Their seeds were checked separately, for example:

```bash
printf 'VerifiableDraw seed v1\nmanual 2018-11-09T16:00:00+11:00 12,31,7,25,3,38,19,6,33,21' | sha256sum
```

They're test vectors: anyone who builds or rewrites the draw can check that they get exactly these files. The draw result was drawn from the **real** seed sources: the values NIST, Bitcoin, drand and Ethereum published at the times in the request (10 April 2026, 1 pm, Melbourne time, and Bitcoin block 944417), with all their evidence. No verifiable draw was held for that by-election, so the order is not the real ballot order.

The files' `version` is `3.0.0+0123456789abcdef0123456789abcdef01234567`, the illustrative version the user guides show, so that the guides' examples and fingerprints are exactly the program's output. They were made with:

```bash
cd BallotDraw
dotnet build Code/VerifiableDraw -o /tmp/vd \
    -p:IncludeSourceRevisionInInformationalVersion=false \
    -p:InformationalVersion=3.0.0+0123456789abcdef0123456789abcdef01234567
cd Code/VerifiableDraw/Tests/TestData/nepean-2026
dotnet /tmp/vd/VerifiableDraw.dll publish nepean-2026.request.yaml
dotnet /tmp/vd/VerifiableDraw.dll draw nepean-2026.draw.yaml
# a manual draw's numbers are given with --manual, for example:
# dotnet /tmp/vd/VerifiableDraw.dll draw candidates_2018.draw.yaml --manual "12, 31, 7, 25, 3, 38, 19, 6, 33, 21"
```

Only remake them if the method changes on purpose: a change to the code must never need new files, because that would mean the method itself had changed. Remaking the draw result gets the values from the sources again, and needs the internet. (The Nepean and 2026 draw results were remade once, on 20 December 2026, when NIST's certificate chain was added to the evidence: every seed and order stayed the same.)

`verify` checks the draw result offline, against the published draw file, using only its evidence. NIST's certificate is checked against the chain of issuers in the evidence, so no test needs this computer's trusted certificate authorities except the one that checks the draw's own trust check.
