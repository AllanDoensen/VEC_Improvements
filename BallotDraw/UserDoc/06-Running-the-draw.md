# Running the draw

This guide explains how to use the draw program. It is for the VEC staff who check the draw request, make the published draw file and run the draw. It is also for candidates, parties and anyone else who wants to check a draw result with the program. The terms used here are defined in the [overview](01-Overview.md#4-key-terms).

## 1. What the program does

The draw program has four main commands. They follow the steps in the [overview](01-Overview.md#5-how-it-works-step-by-step):

| Command | Who uses it | What it does |
| --- | --- | --- |
| `check` | VEC staff | Checks a draw request, and lists what it sets out (section 4). |
| `publish` | VEC staff | Checks a draw request, then writes the published draw file and its fingerprint file (section 5). |
| `draw` | VEC staff, or anyone | Gets the seed sources' values, runs every draw, and writes the draw result and its fingerprint file (section 6). |
| `verify` | Anyone | Checks a draw result against its published draw file (section 7). |

A fifth command, `seed`, looks up a single seed source's value (section 8).

Each command either finishes its work or stops with a message saying what is wrong.

## 2. Getting the program

The draw program is open source, in this repository, in `BallotDraw/Code/VerifiableDraw`. It is written in C#, for .NET, which runs on Windows, macOS and Linux. So far it has been tested on Linux only. To run it, you need:

- **the .NET SDK, version 10.** On Ubuntu, the script in [`BallotDraw/Setup/`](../Setup/) installs it. On other systems, install it from Microsoft's .NET website.
- **a copy of the program's code.** Use the exact version the VEC has published, so that your copy is the same program. The `version` line in each file the program makes names the exact code it was built from (see [The published draw file](04-The-published-draw-file.md#4-what-is-in-it), section 4).
- **an internet connection, for `draw` and `seed` only.** `check` also uses the internet for one warning (section 4). `publish` and `verify` don't need it.

To run a command, open a terminal in the program's folder, and type `dotnet run --` followed by the command. For example:

```bash
cd BallotDraw/Code/VerifiableDraw
dotnet run -- check nepean-2026.request.yaml
```

The first run takes a little longer, while the program is built. Give each file's name with its path from the program's folder, or its full path.

The examples in this guide use the [2026 Nepean District by-election](Examples/nepean-2026/), as in the other guides. Each of the [examples](Examples/) goes through the whole process, with the program's output at each step. The program version in them is illustrative, as in guides [04](04-The-published-draw-file.md#3-a-complete-example) and [05](05-The-draw-result.md#3-a-complete-example).

## 3. File names

Each file the program makes is named after the file it was made from, in the same folder, unless you give another name:

| From | The program makes |
| --- | --- |
| `nepean-2026.request.yaml` or `nepean-2026.yaml` (the draw request) | `nepean-2026.draw.yaml` (the published draw file) |
| `nepean-2026.draw.yaml` (the published draw file) | `nepean-2026.result.yaml` (the draw result) |

With each file, it writes a fingerprint file of the same name with `.sha256` on the end.

**The program never replaces a file that exists.** If the file it would write is already there, it stops and says so. This protects a file that has been published. To make the file again, move or delete the old one first, or give another name.

## 4. Checking the draw request

```bash
dotnet run -- check nepean-2026.request.yaml
```

If the draw request has errors, the program lists every one, each with its line and column, and ends with `Not ready`. Fix them all, then check again. [Writing the draw request](02-Writing-the-draw-request.md) explains what each part must hold.

If there are no errors, the program lists what the draw request sets out, for you to confirm, and ends with `Ready to publish.`:

```
Election: 2026 Nepean District By-election
Prepared from: VEC Nepean District by-election results page, first preference results
Seed: nist at 2026-04-10T13:00:00+10:00 (Melbourne time 2026-04-10 13:00), window 15 minutes
  Warning: this time has already passed, so this value may already be public.
Seed: bitcoin block 944417, once 2 blocks are on top of it
  Warning: block 944417 has already been mined (the newest block is 980879), so its hash may already be public.
Seed: drand at 2026-04-10T13:00:00+10:00 (Melbourne time 2026-04-10 13:00)
  Warning: this time has already passed, so this value may already be public.
Seed: ethereum at 2026-04-10T13:00:00+10:00 (Melbourne time 2026-04-10 13:00)
  Warning: this time has already passed, so this value may already be public.
Draws: 1 draw, 8 entries
  Nepean District: 8 entries
Ready to publish.
```

Confirm:

- **The seed times.** Each is shown as it will be recorded, with its offset from Coordinated Universal Time, then as Melbourne local time. Check that the Melbourne time is the one you meant.
- **The warnings.** This example's seed times are in the past, so every source has a warning. For a real draw there should be none: choose later times, or a later Bitcoin block, and check again. The Bitcoin warning needs the internet: without it, there is no warning, so check the newest block yourself. A public manual draw never has a warning: its timing is for the VEC to manage.
- **The totals.** The number of draws, and of entries in each, must be what you expect.

`check` writes nothing.

## 5. Making the published draw file

```bash
dotnet run -- publish nepean-2026.request.yaml
```

`publish` checks the draw request exactly as `check` does, and lists the same things. If there are no errors, it writes the published draw file and its fingerprint file:

```
Wrote nepean-2026.draw.yaml and its fingerprint file nepean-2026.draw.yaml.sha256.
Fingerprint: f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc
Publish both files before the first seed time.
```

The VEC then publishes both files, and the fingerprint, before the first seed time. Candidates and parties check them as set out in [The published draw file](04-The-published-draw-file.md#10-checking-the-published-draw-file), section 10.

The warnings don't stop `publish`. Check that there are none before publishing.

## 6. Running the draw

```bash
dotnet run -- draw nepean-2026.draw.yaml --fingerprint f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc
```

Give `--fingerprint` the fingerprint the VEC published. The program then refuses to run the draw from any other file, such as an earlier version that was corrected:

```
Can't draw: the published draw file's fingerprint is 96e034a85a3b857f61726dadefdcf64f5bc93b2eecebf318c720e72067b571dd, but f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc was expected. This isn't the published file.
```

When it runs, the program gets each seed source's value from the internet, checks it, and lists it, then runs every draw:

```
Published draw file: nepean-2026.draw.yaml, fingerprint f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc
Seed: nist at 2026-04-10T13:00:00+10:00: used, f658ffc97272f7b412452c386b576ba6534f29e5ff787355738a0a98a8e2f4431c57d7b8c3fe3c7b4b16dfceaea59f7344e1d6af42892a80594aaead867c99a5
Seed: bitcoin block 944417: used, 0000000000000000000186752d8212d0df886dd2165a9da207545a46182793f6
Seed: drand at 2026-04-10T13:00:00+10:00: used, 6897551768954d394963be51cb72962ba4a7e897098c24d4b9224d17f4bdf7b6
Seed: ethereum at 2026-04-10T13:00:00+10:00: used, 5dcece5d65c0fc865b075178b40216fd7df32e61226c6e888865acce7f198c2a
Seed: combined, 4699b123c69407847590700791c1ff886de938872d15594164ed5aafae781dd4
Wrote nepean-2026.result.yaml and its fingerprint file nepean-2026.result.yaml.sha256.
Fingerprint: f097b35f9796cae529d11f8b76ab9c958ece40ebbaeba83e81dd3b45b344ed27
Drew 1 draw. Publish both files.
```

The VEC then publishes the draw result and its fingerprint file. [The draw result](05-The-draw-result.md) explains what is in it.

Anyone can run the draw in the same way. With the same version of the program, they get exactly the same draw result, with the same fingerprint. With another version, they get the same seed and the same order in every draw.

### 6.1 When to run it

Run the draw after the last seed time has passed, and once every value can be checked. Each source's value is ready at a different time:

| Source | Ready |
| --- | --- |
| NIST | Usually within a minute of its time. If NIST publishes no valid value, the program waits until the window has ended, 15 minutes after the time unless the draw request set another window, plus a minute. |
| drand | Within seconds of its time. |
| Ethereum | Once the blocks after its time are final, about 15 minutes after its time. |
| Bitcoin | Once the block has been mined and 2 more blocks are on top of it. Blocks come about every 10 minutes, but the times vary. |
| Public manual draw | Once the draw has been held, and its numbers are typed in (section 6.2). |

If you run it too early, nothing is lost: the program says what it is waiting for, and writes nothing (section 6.3).

The draw program checks NIST's certificate against the certificate authorities that the computer running the draw trusts. Keep that computer's updates current.

### 6.2 A public manual draw

If the published draw file names a public manual draw, give the numbers drawn with `--manual`, in quote marks, separated by commas:

```bash
dotnet run -- draw candidates_2022.draw.yaml --fingerprint 7c0e3dfeb11067d157c089a00fb776cc8d219bcf54f95614a2db7ccf17987ed3 --manual "27, 4, 15, 36, 9, 22, 1, 30, 18, 11"
```

This is the [2022 state election example](Examples/state-2022/). Its numbers are made up: no such draw was held.

Spaces and zeros in front don't matter: `09` and `9` are the same number. The program lists the numbers as it will record them:

```
Seed: manual draw at 2022-11-11T16:00:00+11:00: used, 27,4,15,36,9,22,1,30,18,11
```

The program can't tell whether these are the numbers that were drawn. A number typed wrongly gives a different seed, and a different result. Check the numbers listed against the VEC's record of the draw before the draw result is published. The VEC's procedure says who checks them.

Without `--manual`, the program stops:

```
Can't draw yet: The published draw file names a public manual draw, so its numbers are needed: give them with --manual, as announced at the draw, separated by commas.
```

`--manual` is refused if the published draw file names no manual draw.

### 6.3 If it can't draw yet

If a value isn't ready, or can't be got or checked, the program stops with a message that starts `Can't draw yet`, says why, and writes nothing. For example:

```
Can't draw yet: Block 975134 has only 1 block on top of it at blockstream.info so far. Wait for 2, about 10 more minutes.
```

Wait, and run the same command again. Running it again is always safe: until it succeeds, there is no draw result, and once it succeeds, it won't replace the draw result.

The program checks each Bitcoin and Ethereum value against two providers. If one of them can't be reached, the program stops, and running it again later usually works.

### 6.4 If a source never gives a value

A NIST source that gives no valid value within its window is left out, and the draw goes ahead with the other sources (see [The draw result](05-The-draw-result.md#62-left-out-sources), section 6.2). Every other source is never left out: the draw can't be run without it.

So if a source never gives a value, for example because its service closes or the public manual draw can't be completed, there can be no draw result from that published draw file. What happens then is for the VEC's procedure, set out before the draw. One way is to make a new published draw file, with new seed sources whose times are in the future, and publish it, as for a correction (see the [overview](01-Overview.md#5-how-it-works-step-by-step), section 5).

## 7. Checking a draw result

```bash
dotnet run -- verify nepean-2026.draw.yaml nepean-2026.result.yaml --fingerprint f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc
```

Give it the published draw file, the draw result and, with `--fingerprint`, the fingerprint the VEC published before the draw. `verify` doesn't use the internet. It checks everything it can from the two files alone:

- that the published draw file is exactly what the program writes, with every draw seed correct
- every seed value, from its evidence
- the seed, from the values
- every draw, by running it again: the draw result must be exactly what the program would write, byte for byte

It lists what it checked, then anything the evidence can't show, then `Verified.`:

```
Published draw file: fingerprint f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc, as the draw result records, and it is exactly what the program writes, with every draw seed correct.
Seed: nist at 2026-04-10T13:00:00+10:00: used, f658ffc97272f7b412452c386b576ba6534f29e5ff787355738a0a98a8e2f4431c57d7b8c3fe3c7b4b16dfceaea59f7344e1d6af42892a80594aaead867c99a5. Checked: pulse 1737707 is the first valid pulse in the window (the pulse before it is at 2026-04-10T02:59:00.000Z), its output value, its link to the pulse before it, NIST's certificate and its whole chain to the root (from the evidence alone), and NIST's signature.
Seed: bitcoin block 944417: used, 0000000000000000000186752d8212d0df886dd2165a9da207545a46182793f6. Checked: the hashes, links and proof of work of blocks 944416 to 944419 (2 on top).
Seed: drand at 2026-04-10T13:00:00+10:00: used, 6897551768954d394963be51cb72962ba4a7e897098c24d4b9224d17f4bdf7b6. Checked: round 27662212 is the first at or after the time, the League of Entropy's signature on it, and randomness = SHA-256(signature).
Seed: ethereum at 2026-04-10T13:00:00+10:00: used, 5dcece5d65c0fc865b075178b40216fd7df32e61226c6e888865acce7f198c2a. Checked: block 24846501 is the first at or after the time, the three headers' hashes and links, and the value is block 24846502's prevRandao.
Seed: 4699b123c69407847590700791c1ff886de938872d15594164ed5aafae781dd4: the SHA-256 of the sources' values, as documented.
Draws: drew 1 draw again. The draw result is exactly what the program writes, byte for byte: every value, every piece of evidence, every draw's seed and every order.
Published draw file: its fingerprint is the one given with --fingerprint.
Not shown by the draw result: nist at 2026-04-10T13:00:00+10:00: that NIST's certificate authority was trusted when the draw was run. The evidence shows NIST's certificate chains to the root "DigiCert Global Root G2" (SHA-256 fingerprint cb3ccbb76031e5e0138f8dd39a23f9de47ffc35e43c1144cea27d46a5ab1cb5f); the draw checked then that this root was trusted. Lists of trusted roots, such as Mozilla's, show which roots were trusted when.
Not shown by the draw result: bitcoin block 944417: that it is still in Bitcoin's main chain. Any block explorer shows block 944417's hash.
Not shown by the draw result: ethereum at 2026-04-10T13:00:00+10:00: that block 24846502 was finalized. Any Ethereum block explorer shows block 24846502's hash and whether it's finalized.
Verified.
```

Check each `Not shown by the draw result` line yourself, as it says (see also [The draw result](05-The-draw-result.md#8-checking-the-draw-result), section 8). For a public manual draw, that means comparing the numbers with the VEC's record of the draw.

If the draw result was made by another version of the program, `verify` adds a `Note` line naming both versions. The result is still checked in full: the seed and every draw's order must be the same, whatever the version.

If anything doesn't match, `verify` stops at the first problem, with a line that starts `NOT VERIFIED`, saying what is wrong. For example, if two entries in a draw result are swapped:

```
NOT VERIFIED: The draw result isn't exactly what the program writes. They differ from line 324:
  in the file:         entry: "HERCUS, Darren (Pauline Hanson's One Nation)"
  expected:            entry: "WILDE, Milton (End Mass Immigration – Reform AU)"
```

Report anything that isn't verified to the VEC straight away.

## 8. Looking up one value

`seed` gets and checks one seed source's value, without a draw. Use it to see a value for yourself, or to try a source before naming it in a draw request:

```bash
dotnet run -- seed nist 2026-04-10T13:00:00+10:00
dotnet run -- seed drand 2026-04-10T13:00:00+10:00
dotnet run -- seed ethereum 2026-04-10T13:00:00+10:00
dotnet run -- seed bitcoin 944417
```

Here, unlike in the draw request, each time must include its offset from Coordinated Universal Time, as it is written in the published draw file. The program lists what it checked, then the value.

`seed` gives a source's own value, before the draw program combines it with the others. The value it gives for NIST is the first pulse at or after the time, without the NIST window: if that pulse isn't valid, the draw itself may use a later one, or leave NIST out.
