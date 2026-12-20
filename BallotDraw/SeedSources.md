# Random seed sources

The proposed draw ([ReadMe](ReadMe.md)) needs a random seed that nobody can know or choose before the candidate lists are fixed, and that anyone can look up afterwards. This page lists sources that could provide one.

A good source for the ballot draw:

- **Can't be predicted:** nobody can know the value before it's published.
- **Is hard to bias:** nobody, including whoever runs it, can steer the value towards an outcome they want.
- **Can be checked:** anyone can confirm the value afterwards, ideally without trusting a single organisation.
- **Can be named in advance:** the VEC can say beforehand exactly which value will be used (for example, "the pulse at 2:00 pm AEDT on the final nomination day").
- **Will still be there:** the value stays publicly available for years, so the draw can be re-checked in any later dispute.

## Summary

| Source | Run by | New value | Who you trust | Main weakness |
| --- | --- | --- | --- | --- |
| [Bitcoin block hash](#bitcoin-block-hash) | Open network | About every 10 minutes | No single party | A miner could throw away a block, at a large cost |
| [drand (League of Entropy)](#drand-league-of-entropy) | Group of independent organisations | Every 3 seconds (quicknet) | That most of the group's members don't collude | Relies on the group continuing to run |
| [NIST Randomness Beacon](#nist-randomness-beacon) | US government (NIST) | Every 60 seconds | NIST | One operator. Still labelled beta |
| [Random UChile](#random-uchile) | University of Chile | Every 60 seconds | University of Chile | One operator |
| [Inmetro beacon](#inmetro-beacon-brazil) | Brazil's metrology institute | Regular pulses (interval not confirmed) | Inmetro | One operator. Its website didn't respond when checked |
| [Ethereum RANDAO](#ethereum-randao) | Open network | Every 12 seconds | No single party | The last block proposer can bias it slightly |
| [Lottery results](#lottery-results) | Lottery operator | Each scheduled draw | The lottery operator and its regulator | Few possible values. Only on draw nights |
| [Commit-reveal by the parties](#commit-reveal-by-the-parties) | The candidates and parties | Once, for the draw | That at least one participant is honest | The last to reveal can refuse to reveal |
| [A single public physical draw](#a-single-public-physical-draw) | The VEC | Once, for the draw | People watching, or a recording | Must be watched to be trusted |

## Sources

### Bitcoin block hash

Each new Bitcoin block has a hash that nobody can know in advance. The VEC would name a specific future block by its number ("block height"). Bonneau, Clark and Goldfeder showed that biasing this value would mean attacking Bitcoin itself, which has a monetary cost that can be measured. [1] The cost here is that a miner would have to throw away a valid block and give up its reward. That's worth far more than any plausible gain from a ballot position.

- **Timing:** blocks arrive about every 10 minutes on average, but not on a schedule, so the block's arrival can't be fixed to the minute. Naming a block by a time instead ("the first block after noon") doesn't work well: miners set their blocks' time stamps themselves, so the miner who finds a block near the cut-off could choose whether theirs is the one used.
- **Settling:** a recent block can occasionally be replaced (a chain reorganisation). Waiting for a couple more blocks on top of it before using the value avoids this.

The draw program can already fetch and check the block at a given height: see [`Code/VerifiableDraw/`](Code/VerifiableDraw/ReadMe.md#bitcoin-block-hash).

### drand (League of Entropy)

drand is a public randomness service run by the League of Entropy, a group of independent organisations. Each value is produced jointly: a set number of members must cooperate to make it, and nobody can predict or choose it unless that many members collude. Each value is a signature that anyone can check against the group's published key. The "quicknet" network has produced a new value every 3 seconds since 2023. At launch, 12 of its 22 nodes had to cooperate to produce each value. A member organisation can run more than one node, so the number of separate organisations that would need to collude may be lower. [2]

- **Timing:** values are numbered by round and come at fixed times, so the VEC can name the exact round in advance.

The draw program can already fetch and check the drand round for a given time: see [`Code/VerifiableDraw/`](Code/VerifiableDraw/ReadMe.md#drand).

### NIST Randomness Beacon

Run by the US National Institute of Standards and Technology. It publishes a 512-bit random value every 60 seconds. Each value is signed and linked to earlier ones, so the record can't be changed afterwards. [3] NIST still labels version 2.0 "beta". It is a single operator, so using it means trusting NIST.

The draw program can already fetch and check a NIST pulse for a given time: see [`Code/VerifiableDraw/`](Code/VerifiableDraw/ReadMe.md#nist-randomness-beacon).

### Random UChile

Run by the University of Chile. It publishes a 512-bit value every 60 seconds, using the same format as NIST. Its inputs include a hardware random number generator and outside data such as readings from Chile's national seismology centre. [4][5] Chile's Comptroller General has piloted it for selecting government bodies for audit, which is a close parallel to a ballot draw. [4] In December 2026 its service returned only server errors, so the draw program doesn't support it yet.

### Inmetro beacon (Brazil)

Run by Inmetro, Brazil's national metrology institute. It implements NIST's beacon protocol (NISTIR 8213), so its pulses have the same format as NIST's. It was developed in Inmetro's own Master's programme, and its source code is published under the MIT licence. [8] Its website, beacon.inmetro.gov.br, didn't respond when checked in December 2026, so its current status and pulse interval aren't confirmed.

### Ethereum RANDAO

The Ethereum network produces a shared random value that changes with each block. Ethereum's own specification warns that each block's proposer can bias it slightly, by choosing whether or not to publish their block. [6] This is a real but small weakness. It's best used only together with other sources.

The draw program can already fetch and check the RANDAO value for a given time: see [`Code/VerifiableDraw/`](Code/VerifiableDraw/ReadMe.md#ethereum).

### Lottery results

Results of a scheduled public lottery draw, such as the Saturday night lotto draw (called TattsLotto in Victoria, and Saturday Lotto in most other states). These are already widely trusted, regulated and witnessed. But each draw has relatively few possible outcomes (about 8 million for 6 numbers from 45), and draws happen only on set nights. The seed must be published after nominations close and as soon as practicable afterwards, so a lottery draw is unlikely to fit the timing. The draw program can take a lottery's result as a [public manual draw](Code/VerifiableDraw/ReadMe.md#public-manual-draw).

### Commit-reveal by the parties

Every party, and any candidate who wants to, picks a secret random number and publishes a fingerprint of it (its hash) before the draw. Once all fingerprints are in, everyone reveals their number. The seed combines all of them. If even one participant chose honestly, nobody could control the result.

- **Weakness:** the last person to reveal can see everyone else's numbers first. If they don't like the result, they can refuse to reveal. The rules would need to decide in advance what happens then. For example, the missing number could be left out, or a public beacon value used in its place.
- **Strength:** it fits the idea that the parties themselves run the draw.

### A single public physical draw

The VEC already keeps a lottery barrel with numbered balls as its fallback method. [7] One public, recorded draw of a few balls, held once for the whole state, could produce the seed for all 96 draws. That keeps a ceremony that people already understand, at a fraction of the current cost. The draw program supports this as a [public manual draw](Code/VerifiableDraw/ReadMe.md#public-manual-draw): the draw request names its time and the VEC's description of it, and the numbers drawn are typed in when the draw is run. The VEC decides the form of the draw and justifies it.

## Combining sources

The seed can be made by hashing several sources torgether, for example a Bitcoin block hash, a drand round and a NIST pulse. The result is unpredictable as long as any one of them is. This guards against any single source failing or being compromised.

All the sources and their exact times must be named in advance, and all must be published after the candidate lists are fixed. Otherwise whoever controls the last source to be published could see the others first and choose a value that suits them.

The draw program does this: the draw request names the sources and their times, the published draw file fixes them with the entries, and the seed is the SHA-256 of all their values. A NIST source with no valid value within a set window (15 minutes by default) is left out. Bitcoin, drand and Ethereum have no window: the draw waits for them. See [`Code/VerifiableDraw/`](Code/VerifiableDraw/ReadMe.md#seed-sources).

## References

1. Joseph Bonneau, Jeremy Clark and Steven Goldfeder, ["On Bitcoin as a public randomness source"](https://eprint.iacr.org/2015/1015), Cryptology ePrint Archive 2015/1015.
2. drand, ["quicknet is live"](https://docs.drand.love/blog/2023/10/16/quicknet-is-live), 16 October 2023.
3. NIST, [Interoperable Randomness Beacons: Beacon 2.0](https://csrc.nist.gov/projects/interoperable-randomness-beacons/beacon-20).
4. Communications of the ACM, [article on Random UChile and public randomness](https://cacm.acm.org/?p=114183).
5. CLCERT, [Random UChile beacon documentation](https://www.github.com/clcert/beacon-docs).
6. Ethereum, [EIP-4399: Supplant DIFFICULTY opcode with PREVRANDAO](https://eips.ethereum.org/EIPS/eip-4399), security considerations.
7. Victorian Electoral Commission, [Become a state election candidate](https://www.vec.vic.gov.au/candidates-and-parties/become-a-state-election-candidate), section "Ballot paper order".
8. Inmetro Beacon Engine, [source code](https://github.com/leandrofpk/beacon-engine) ("an implementation of the NISTIR 8213 protocol"), since moved to [siccciber/RandBeacon](https://github.com/siccciber/RandBeacon).
