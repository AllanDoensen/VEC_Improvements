# The draw result

This guide explains the draw result: what it is, what is in it, and how to check it. It is for VEC staff who run the draw and publish the result, and for candidates, parties and anyone else who checks it. The terms used here are defined in the [overview](01-Overview.md#4-key-terms).

## 1. What the draw result is

The draw result is the outcome of a ballot draw, with the evidence needed to check it. It records:

- which published draw file the draw was run from
- the value each seed source gave, with the evidence for it, and how the values were combined into the seed
- for every draw, its seed and its entries in the order drawn

The draw result can be checked by anyone, at any time, without trusting the VEC or the draw program's operator. The one exception is a public manual draw: its numbers are checked against the VEC's record of the draw (section 6.3). Running the draw again from the same published draw file gives the same result.

## 2. How it is made

The draw program makes the draw result from the published draw file, and from nothing else:

1. After the last seed time has passed, VEC staff run the draw on the published draw file.
2. The draw program checks the published draw file, including every draw seed.
3. It gets each seed source's value, checks it, and keeps the evidence. A source that gives no valid value in time is left out (section 6.2). The numbers of a public manual draw are typed in by the person running the draw.
4. It combines the values into the seed, works out each draw's seed, and puts each draw's entries in order.
5. It writes the draw result and its fingerprint file.
6. The VEC publishes both files.

Nobody edits the draw result. Anyone who runs the draw on the same published draw file, with the same version of the draw program, gets exactly the same draw result, byte for byte, and the same fingerprint.

## 3. A complete example

This is the draw result for the 2026 Nepean District by-election, from the [Nepean example](Examples/nepean-2026/), run from the published draw file in [The published draw file](04-The-published-draw-file.md#3-a-complete-example). No verifiable draw was held, so this is not the real ballot order. But the seed values are the real values the four seed sources published at the times named, and the order shown is the one they give. The program version is illustrative.

Some evidence is long: the NIST evidence alone includes NIST's certificate and the certificates that issued it. Lines marked `# …` show where parts have been left out of this guide; they are not in the file.

The file `nepean-2026.result.yaml`:

```yaml
# Draw result, made by the draw program from a published draw file.
# Don't edit it: any change gives a different fingerprint.
method: "VerifiableDraw v3"
version: "3.0.0+0123456789abcdef0123456789abcdef01234567"
election: "2026 Nepean District By-election"
published_draw_file:
  name: "nepean-2026.draw.yaml"
  fingerprint: "f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc"
seed:
  combined: "4699b123c69407847590700791c1ff886de938872d15594164ed5aafae781dd4"
  hashed_text: |-
    VerifiableDraw seed v1
    nist 2026-04-10T13:00:00+10:00 15 f658ffc97272f7b412452c386b576ba6534f29e5ff787355738a0a98a8e2f4431c57d7b8c3fe3c7b4b16dfceaea59f7344e1d6af42892a80594aaead867c99a5
    bitcoin 944417 0000000000000000000186752d8212d0df886dd2165a9da207545a46182793f6
    drand 2026-04-10T13:00:00+10:00 6897551768954d394963be51cb72962ba4a7e897098c24d4b9224d17f4bdf7b6
    ethereum 2026-04-10T13:00:00+10:00 5dcece5d65c0fc865b075178b40216fd7df32e61226c6e888865acce7f198c2a
  sources:
    - source: "nist"
      time: "2026-04-10T13:00:00+10:00"
      window_minutes: 15
      used: true
      value: "f658ffc97272f7b412452c386b576ba6534f29e5ff787355738a0a98a8e2f4431c57d7b8c3fe3c7b4b16dfceaea59f7344e1d6af42892a80594aaead867c99a5"
      evidence:
        previous:
          uri: "https://beacon.nist.gov/beacon/2.0/chain/2/pulse/1737706"
          # … every other field of the pulse, including its time stamp, 2026-04-10T02:59:00.000Z
        pulse:
          uri: "https://beacon.nist.gov/beacon/2.0/chain/2/pulse/1737707"
          # … every other field of the pulse, including its time stamp, 2026-04-10T03:00:00.000Z
        certificates:
          # … NIST's certificate, and the certificates that issued it up to the root, in PEM form
    - source: "bitcoin"
      height: 944417
      used: true
      value: "0000000000000000000186752d8212d0df886dd2165a9da207545a46182793f6"
      evidence:
        block:
          height: 944417
          hash: "0000000000000000000186752d8212d0df886dd2165a9da207545a46182793f6"
          time: "2026-04-10T03:07:33Z"
        blocks_on_top: 2
        providers:
          - "blockstream.info"
          - "mempool.space"
        headers:
          # … the block before, the block, and the 2 on top
    - source: "drand"
      time: "2026-04-10T13:00:00+10:00"
      used: true
      value: "6897551768954d394963be51cb72962ba4a7e897098c24d4b9224d17f4bdf7b6"
      evidence:
        chain_hash: "52db9ba70e0cc0f6eaf7803dd07447a1f5477735fd3f661792ba94600c84e971"
        # … the chain's other details: its scheme, public key, start time and period
        round: 27662212
        round_time: "2026-04-10T03:00:00Z"
        signature: "b22a3b86834e7e9728bd9097c7b38fa1a909a769a4bbc3a453c1dd00a162aeae3556ec9ad7448db2007212b8bb11a77b"
        randomness: "6897551768954d394963be51cb72962ba4a7e897098c24d4b9224d17f4bdf7b6"
        relay: "api.drand.sh"
    - source: "ethereum"
      time: "2026-04-10T13:00:00+10:00"
      used: true
      value: "5dcece5d65c0fc865b075178b40216fd7df32e61226c6e888865acce7f198c2a"
      evidence:
        providers:
          - "ethereum-rpc.publicnode.com"
          - "eth-pokt.nodies.app"
        previous:
          number: 24846500
          hash: "6e2d7971b48252a4f5f70c98a3719dc0ded82c3011e68ca2d71fe5f1fae3a9e7"
          time: "2026-04-10T02:59:59Z"
          header:
            # … every field of the block header
        block:
          number: 24846501
          hash: "e3a6d0c880f7cbe1b64588627f89bd13ca0488a525e923abf89b74a6080c90af"
          time: "2026-04-10T03:00:11Z"
          header:
            # … every field of the block header
        next:
          number: 24846502
          hash: "92fd112d008a7155090bef0303d4245c6590283eebb79e6520d1392e4b8bdda7"
          time: "2026-04-10T03:00:23Z"
          header:
            # … every field of the block header
draws:
  "Nepean District":
    draw_seed: "a37da5edc44a5841c4807d08a9f6a82601583d921e083efa54399804ee8136fd"
    seed: "d916171bc15fa69950b8c2c9aa921bded684e9c5530f41d72220ea1905e421e5"
    order:
      - position: 1
        entry: "WILDE, Milton (End Mass Immigration – Reform AU)"
      - position: 2
        entry: "HERCUS, Darren (Pauline Hanson's One Nation)"
      - position: 3
        entry: "MARSH, Anthony (Liberal)"
      - position: 4
        entry: "THOMPSON, Renee (Legalise Cannabis)"
      - position: 5
        entry: "HEALY, Sianan (The Greens)"
      - position: 6
        entry: "ANGELICO, Peter (Libertarian)"
      - position: 7
        entry: "SMITH, Reade (Affordable Housing Now – Sustainable Australia Party)"
      - position: 8
        entry: "HUTCHISON, Tracee"
```

Its fingerprint file, `nepean-2026.result.yaml.sha256`, has the same form as the published draw file's (see [The published draw file](04-The-published-draw-file.md#7-the-fingerprint), section 7):

```
f097b35f9796cae529d11f8b76ab9c958ece40ebbaeba83e81dd3b45b344ed27  nepean-2026.result.yaml
```

## 4. What is in it

| Part | What it is |
| --- | --- |
| Header comment | Two fixed lines saying what the file is. They are the same in every draw result. |
| `method` | The draw method, the same as in the published draw file. |
| `version` | The version of the draw program that ran the draw. See section 5. |
| `election` | The name of the election, from the published draw file. |
| `published_draw_file` | The `name` of the published draw file the draw was run from, and its `fingerprint`. |
| `seed` | The seed, how it was made, and the evidence for every value. See section 6. |
| `draws` | Every draw, in the same order as in the published draw file. |
| Draw name | The name of each draw, exactly as in the published draw file. |
| `draw_seed` | The draw's draw seed, copied from the published draw file. |
| `seed` (under a draw) | The draw's own seed, made from the seed and the draw seed. See section 7. |
| `order` | The draw's entries in the order drawn. Each has its `position`, starting from 1, and its `entry`, exactly as in the published draw file. |

The draw result doesn't repeat the published draw file's `prepared_from` or the draws' notes. They are in the published draw file, which the fingerprint identifies.

## 5. One exact form

The draw result is written in the same exact form as the published draw file: UTF-8 text, each line ending in a single line feed character, the parts and draws in a fixed order, and every text value in double quotes. Numbers, such as block numbers and positions, and `true` or `false`, are written without quotes. The one exception is `hashed_text`, which is written as a block of lines so that it can be read exactly as it was hashed.

The draw result contains no date or time of the run, and nothing else about the computer it was run on. So everyone who runs the draw on the same published draw file, with the same version of the draw program, gets a byte-for-byte identical file.

The `version` line shows which program ran the draw: its release number, then the identifier of the exact program code it was built from. It doesn't affect the result. Another version of the program that uses the same method gives the same seed and the same order in every draw; only its `version` line, and so its fingerprint, differ.

## 6. The seed

### 6.1 How the values are combined

The seed is the SHA-256 hash of the `hashed_text`: the line `VerifiableDraw seed v1`, then one line for each seed source, in the fixed order of the published draw file, with no line break at the end. Each source's line gives the source, its time or block number exactly as in the published draw file, the NIST window, and the value:

| Source | Line |
| --- | --- |
| NIST | `nist`, the time, the window in minutes, the value |
| Bitcoin | `bitcoin`, the block number, the block's hash |
| drand | `drand`, the time, the value |
| Ethereum | `ethereum`, the time, the value |
| Public manual draw | `manual`, the time, the numbers drawn |

Anyone can check the seed with standard tools. On Linux, using the example (each `\n` starts a new line):

```bash
printf 'VerifiableDraw seed v1\nnist 2026-04-10T13:00:00+10:00 15 f658ffc97272f7b412452c386b576ba6534f29e5ff787355738a0a98a8e2f4431c57d7b8c3fe3c7b4b16dfceaea59f7344e1d6af42892a80594aaead867c99a5\nbitcoin 944417 0000000000000000000186752d8212d0df886dd2165a9da207545a46182793f6\ndrand 2026-04-10T13:00:00+10:00 6897551768954d394963be51cb72962ba4a7e897098c24d4b9224d17f4bdf7b6\nethereum 2026-04-10T13:00:00+10:00 5dcece5d65c0fc865b075178b40216fd7df32e61226c6e888865acce7f198c2a' | sha256sum
```

On macOS, use `shasum -a 256` in place of `sha256sum`. Either gives `4699b123c69407847590700791c1ff886de938872d15594164ed5aafae781dd4`, the seed in the example.

### 6.2 Left-out sources

A NIST source is left out of the seed if NIST publishes no valid value within its window. The seed is then made from the other sources. Bitcoin, drand and Ethereum are never left out: their values always arrive, so the draw waits for them. A public manual draw is never left out either: the draw can't be run without its numbers. At least one source must give a value, or there is no draw.

A left-out source stays in the draw result, so that everyone can see it was named, and why it wasn't used. It is marked `used: false`, with the reason, and its evidence:

```yaml
    - source: "nist"
      time: "2026-04-10T13:00:00+10:00"
      window_minutes: 15
      used: false
      left_out: "NIST published no pulse from 2026-04-10T03:00:00Z to 2026-04-10T03:15:00Z."
      evidence:
        # … the pulses either side of the window
```

Its line in the `hashed_text` ends in `none` instead of a value:

```
nist 2026-04-10T13:00:00+10:00 15 none
```

Whether a source is left out is decided only by what the source published, never by when the draw was run, so everyone checking the draw reaches the same answer.

### 6.3 The evidence

For each source, the evidence is enough to check its value without the source's own website, even years later:

| Source | Evidence |
| --- | --- |
| NIST | Every field of the pulse used, exactly as NIST published it, and of the pulse before it, which shows the pulse used was the first at or after the time. Any invalid pulses skipped, with the reason. NIST's certificate, so that NIST's signature can be checked, and the certificates that issued it, up to and including the root certificate authority, so that the whole chain can be checked from the draw result alone, even after that authority is retired. |
| Bitcoin | The block's number, hash and time, and the block headers of the block before, the block, and the 2 blocks on top of it, so that the hashes, the links between blocks and the proof of work can be checked. The two providers the block was checked against. |
| drand | The round, its time and signature, and the details of the drand chain, so that the League of Entropy's signature can be checked. The relay the round came from. |
| Ethereum | Every field of the block headers of the first block at or after the time, the block before and the block after, so that the hashes, the links and the value can be checked. The two providers they were checked against. |
| Public manual draw | None. The draw result records the numbers typed in and the VEC's description of the draw (`form`). Check the numbers against the VEC's record of the draw. |

The numbers of a public manual draw are written one way, whatever way they were typed in: whole numbers separated by commas, with no spaces and no zeros in front. So `07, 23, 31` is written `7,23,31`, and everyone who types in the same numbers gets the same seed.

## 7. Each draw's seed and order

Each draw's seed is the SHA-256 hash of three lines: the method, the seed, then the draw's draw seed, with no line break at the end. On Linux, using the example:

```bash
printf 'VerifiableDraw v3\n4699b123c69407847590700791c1ff886de938872d15594164ed5aafae781dd4\na37da5edc44a5841c4807d08a9f6a82601583d921e083efa54399804ee8136fd' | sha256sum
```

This gives `d916171bc15fa69950b8c2c9aa921bded684e9c5530f41d72220ea1905e421e5`, the Nepean District seed in the example.

The draw program then puts the draw's entries, in their order in the published draw file, into a random order from the draw's seed, using the same shuffle as the VEC's audited ballot draw software. Every possible order is equally likely. Position 1 is the first on the ballot paper, or whatever the first position means for that draw.

A draw with one entry has only one possible result: that entry in position 1.

## 8. Checking the draw result

After the draw result is published, anyone can check it:

1. **Check the fingerprint** of the draw result against the one the VEC published, in the same way as for the published draw file (see [The published draw file](04-The-published-draw-file.md#72-checking-the-fingerprint), section 7.2).
2. **Check it was run from the right file.** The `published_draw_file` fingerprint must match the fingerprint the VEC published before the draw.
3. **Check the seed sources.** Each source, time and block number must match the published draw file. If you wish, look up each value on the source's own website, or check it from the evidence.
4. **Check the seed** from the `hashed_text` (section 6.1), and if you wish, your draw's seed (section 7).
5. **Run the draw again.** The draw program can check a draw result from its evidence alone, without the seed sources' websites, and draw again from the published draw file (see [Running the draw](06-Running-the-draw.md#7-checking-a-draw-result), section 7). With the same version of the program, the result must match the published draw result byte for byte. With another version, every draw's seed and order must match.
6. **Check what the evidence can't show.** The draw program lists these, each starting `Not shown by the draw result`. Depending on the sources, they are:
   - **NIST:** that the root certificate authority NIST's certificate chains to was trusted when the draw was run. Public lists of trusted roots, such as Mozilla's, show which roots were trusted when.
   - **Bitcoin:** that the block is still in Bitcoin's main chain. Any Bitcoin block explorer shows the block's hash.
   - **Ethereum:** that the block after the one used was finalized. Any Ethereum block explorer shows this.
   - **A left-out NIST source:** that NIST published no more pulses in the window. NIST's beacon website shows what was published.
   - **A public manual draw:** that the numbers in the draw result are the numbers drawn. The VEC's record of the draw shows them.

Report anything that doesn't match to the VEC straight away.
