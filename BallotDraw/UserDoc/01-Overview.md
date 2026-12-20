# The verifiable ballot draw: an overview

This guide explains what the verifiable ballot draw is, how it works, and why its results can be trusted. It is written for everyone: VEC staff, candidates, parties, scrutineers, journalists, members of Parliament and the public. It doesn't assume any technical knowledge.

**Status:** the verifiable ballot draw is a proposal. The Victorian Electoral Commission (VEC) does not currently use it.

## 1. What it is

At every Victorian state election, the order of candidates on each ballot paper is decided by lot after nominations close. The verifiable ballot draw is a way of making those draws so that **anyone can check the result for themselves**, instead of having to trust whoever ran them.

It works like this:

1. VEC staff write down every draw to be made, and what is to be drawn in each.
2. That list is published before anyone can know the result.
3. The result is then decided by public random values that nobody can predict or choose.
4. An open program turns the list and the random values into the result. The same list and the same values always give the same result, on any computer, so anyone can run the program and confirm it.

## 2. Why it matters

Being listed first on the ballot paper wins a candidate extra votes. At Australian federal elections from 1984 to 2004, it raised a candidate's primary vote by about one percentage point on average, and by proportionally more for minor-party and independent candidates. [1] Because ballot position is worth votes, the draw must be fair, and everyone must be able to see that it was.

## 3. What changes from today's draw

Today, the VEC runs a separate computerised draw for each district and region, each as a public event. Those who attend see a result appear on screen. The software was independently audited, but no seed or other input is published, so nobody can check afterwards that a particular draw was done correctly. [2]

With the verifiable ballot draw:

- every draw can be checked by anyone, at any time, including years later
- all the draws for an election are made in one run
- nobody needs to attend in person to be sure the draw was fair

The draw itself is unchanged: the program uses the same method as the VEC's audited software to put entries in a random order. What changes is where the randomness comes from, and that everything is published.

## 4. Key terms

| Term | Meaning |
| --- | --- |
| **Draw** | One random ordering, with a name. For example, the order of candidates in one district, or the order of the groups in one region. |
| **Draw seed** | A value worked out from the method and a draw's name, and included in the published draw file. Together with the seed, it decides that draw's result. |
| **Entry** | One thing to be put in order in a draw, written as a line of text. For example, a candidate's name, or a group's name. |
| **Draw request** | The file VEC staff write. It names the election, the draws and their entries, and the seed sources. |
| **Published draw file** | The file the draw program makes from the draw request, and the VEC publishes. Nobody edits it by hand. |
| **Fingerprint** | A code the draw program works out from a file it makes, the published draw file or the draw result, and writes to a fingerprint file published with it. Any change to the file, even one letter, gives a different fingerprint. Anyone can check it with standard tools. |
| **Seed source** | A public source of random values, named in advance: a public service that publishes new random values at regular times, for everyone, or a public manual draw held by the VEC. |
| **Seed** | The value made by combining the seed sources' values. Together with each draw's draw seed, it decides the result of every draw. |
| **Draw result** | The file the draw program makes when it runs the draw. It lists every draw's entries in the order drawn, with the evidence for the seed. |

## 5. How it works, step by step

| Step | Who | What happens |
| --- | --- | --- |
| 1 | VEC | Before the election, the VEC decides the style for writing draws and entries (see the [style guide](03-Style-guide.md)). |
| 2 | VEC staff | After nominations close, staff write the draw request. They list every draw with its entries, and name the seed sources with the times their values will be taken. Every one of those times is in the future. |
| 3 | Draw program | The program checks the draw request and reports any errors. Once it passes, the program makes the published draw file, including each draw's draw seed, and its fingerprint file. |
| 4 | VEC | The VEC publishes the published draw file and its fingerprint file. This happens before any of the seed values exist. |
| 5 | Candidates, parties and the public | They check their own entries in the published draw file. Anyone can check its fingerprint with standard tools, which shows they have the same file. |
| 6 | Seed sources | At the named times, each seed source publishes its new random value, as it does all the time, for everyone. A public manual draw is held in public, and the VEC publishes the numbers drawn. |
| 7 | Draw program | The draw is run. The program combines the seed sources' values into the seed and makes the draw result. Anyone can run it, using the numbers the VEC published for a public manual draw, and everyone gets the same result. |
| 8 | VEC | The VEC publishes the draw result and its fingerprint file. Anyone can check it at any time afterwards. |

The order of these steps is what makes the draw fair. Everything to be drawn is fixed and published before anyone can know the seed. Once the seed is known, the fingerprint means nothing in the published draw file can be changed without everyone being able to tell.

If an error is found in the published draw file, the VEC corrects the draw request, and the program makes a new published draw file with a new fingerprint. Every seed time in it must again be in the future when it is published.

## 6. The seed sources

The internet seed sources are run by organisations other than the VEC, and publish their values publicly. Nobody, including the VEC, can know a value before it is published.

| Seed source | Run by | How often it publishes a new value |
| --- | --- | --- |
| NIST Randomness Beacon | The US National Institute of Standards and Technology | Every minute |
| drand | The League of Entropy, a group of independent organisations | Every 3 seconds |
| Bitcoin | The Bitcoin network | About every 10 minutes |
| Ethereum | The Ethereum network | Every 12 seconds |
| Public manual draw | The VEC | Once, at the time named |

The draw request names which of these to use. A **public manual draw** is numbers drawn by hand in public, such as balls from a barrel, which the person running the draw types in. The VEC decides the form of such a draw and runs it. It is checked differently from the internet sources: nobody can check its numbers from the draw result, so checking it relies on those who watched the draw and on the VEC's record of the numbers.

When several sources are named, their values are combined, so no single organisation decides the seed, and the seed stays unpredictable as long as any one of the sources does.

The draw result records every seed value and the evidence for it, so the result can still be checked if a source's website later closes.

## 7. Why the result can be trusted

- **Everything to be drawn is fixed first.** The published draw file and its fingerprint are published before the seed exists. Nobody can rearrange entries after seeing the seed.
- **Nobody chooses the seed.** It comes from public sources named in advance, at times named in advance. A public manual draw is held in public, in a form published in advance.
- **Every order is equally likely.** The program gives every possible order of a draw's entries the same chance.
- **Each draw is independent.** The result of one draw tells you nothing about the result of another.
- **Anyone can repeat it.** The same published draw file and seed always give the same result. A wrong result would disagree with everyone else's.
- **The program is open.** It is short and freely available, so anyone can read it or have it reviewed.
- **The evidence is kept.** The draw result can still be checked years later.

## 8. What it doesn't do

- **It doesn't check spelling.** The program can't tell whether a name is spelt correctly, or whether an entry is in the right draw. That is why the published draw file is published before the draw: so that the people who know the names can check them.
- **It doesn't interpret entries.** To the program, an entry is a line of text. What an entry contains, such as whether it shows a party, is decided by the VEC for each election.
- **It doesn't decide who may stand.** It only puts in order the entries the VEC lists.

## 9. The guides

| Guide | For | What it covers |
| --- | --- | --- |
| [Writing the draw request](02-Writing-the-draw-request.md) | VEC staff | How to write the draw request. |
| [Style guide](03-Style-guide.md) | VEC staff | Suggested ways to name draws and write entries for a Victorian state election. A guide only: the VEC defines the style for each election. |
| [The published draw file](04-The-published-draw-file.md) | VEC staff, candidates, parties and the public | What the published draw file contains, how draw seeds work, and how to check the file and its fingerprint. |
| [The draw result](05-The-draw-result.md) | VEC staff, candidates, parties and the public | What the draw result contains, how the seed and each draw's order are made, and how to check the result. |
| [Running the draw](06-Running-the-draw.md) | VEC staff, and anyone who checks a draw | How to get the draw program, and how to use it to check a draw request, make the published draw file, run the draw and check a draw result. |
| [Examples](Examples/) | Everyone | Complete draws for the 2018, 2022 and 2026 state elections and the 2026 Nepean by-election: every file, and the process step by step. |

## Sources

1. Amy King and Andrew Leigh, "Are Ballot Order Effects Heterogeneous?", *Social Science Quarterly* 90(1), 2009, pp. 71–87.
2. BMM Australia, *Ballot Draw Review* (VEC.1009.01), 18 July 2022, prepared for the VEC.
