# Examples

Complete examples of the verifiable ballot draw, from four real Victorian elections. Each folder holds every file of one draw, from the draw request to the draw result, and a ReadMe that goes through the process step by step, with the draw program's output at each step.

| Example | Draws | Seed sources | What it shows |
| --- | --- | --- | --- |
| [`nepean-2026/`](nepean-2026/) | 1 | NIST, Bitcoin, drand and Ethereum | A by-election: a single draw. The example used throughout the user guides. |
| [`state-2026/`](state-2026/) | 101 | NIST, Bitcoin, drand and Ethereum | A general election, drawn from the internet seed sources. |
| [`state-2022/`](state-2022/) | 101 | A public manual draw | A general election drawn from a public manual draw alone. It includes a draw with a note. |
| [`state-2018/`](state-2018/) | 100 | A public manual draw | An earlier general election, with party names in capitals, as the VEC wrote them in 2018. |

**No verifiable draw was held at any of these elections.** The entries are the real candidates and groups, as the VEC published them. The seed sources are illustrative: they are what the VEC could have named. So the orders in the draw results are not the real ballot orders.

- For Nepean and 2026, the seed values are the real values the internet sources published at the times named, with all their evidence.
- For 2018 and 2022, the numbers of the public manual draw were made up for the example: no such draw was held.

## The files in each folder

| File | What it is | Explained in |
| --- | --- | --- |
| `NAME.request.yaml` | The draw request | [Writing the draw request](../02-Writing-the-draw-request.md) and the [style guide](../03-Style-guide.md) |
| `NAME.draw.yaml` | The published draw file, made from the draw request | [The published draw file](../04-The-published-draw-file.md) |
| `NAME.draw.yaml.sha256` | Its fingerprint file | [The published draw file](../04-The-published-draw-file.md#7-the-fingerprint), section 7 |
| `NAME.result.yaml` | The draw result, made from the published draw file | [The draw result](../05-The-draw-result.md) |
| `NAME.result.yaml.sha256` | Its fingerprint file | [The draw result](../05-The-draw-result.md) |
| `ReadMe.md` | The example, and the process step by step | |

The commands used at each step are explained in [Running the draw](../06-Running-the-draw.md).

## The program version in the files

Each published draw file and draw result has a `version` line naming the program that made it. In these examples it is `3.0.0+0123456789abcdef0123456789abcdef01234567`, an illustrative version, the same one the user guides show. So the fingerprints in the guides and in these ReadMes are exactly those of these files.

If you run the steps yourself, your program writes its own version, so your files' fingerprints will differ from these. Everything else is the same: every draw seed, the seed and every draw's order. To make the files exactly, build the program with the illustrative version, as the [tests' ReadMe](../../Code/VerifiableDraw/Tests/ReadMe.md#test-data) shows.

## The examples are test data

The draw program's tests use these files. They check that:

- publishing each draw request gives the published draw file, byte for byte
- each fingerprint file is right
- each draw result verifies, and a changed order is caught

The BuildCandidates tests check that the state election draw requests are the ones in [`Data/Candidates/`](../../Data/Candidates/), less the comment line saying which program made them.

Don't edit these files. Any change would break the fingerprints, and the tests would fail.
