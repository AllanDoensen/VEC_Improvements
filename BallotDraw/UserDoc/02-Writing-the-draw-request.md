# Writing the draw request

This guide is for the staff who prepare a ballot draw. It explains how to write the **draw request**: the file you write, which names the election, the draws and their entries, and the seed sources. The terms used here are defined in the [overview](01-Overview.md#4-key-terms).

## 1. What the draw request is

The draw request is a plain text file that you write, or that is exported from the nominations records and then completed by hand. It holds only facts and decisions:

- which election it is
- which seed sources will be used, and when their values will be taken
- the **draws** to be made: each with a name, and a list of the **entries** to be put in order

An entry is any line of text: a candidate's name, a candidate's name with their party, a group's name, or anything else to be drawn. The draw program does not interpret it. It puts the entries of each draw in a random order, and records that order in the **draw result**.

You don't need to put anything in order, and you don't calculate anything. The draw program checks your draw request and turns it into the **published draw file**, and writes its **fingerprint** to a fingerprint file. The VEC publishes both before the draw. You never edit the published draw file yourself.

## 2. The format

The draw request is written in YAML, a simple text format made of labels, values and lists. You can write it in any plain text editor, such as Notepad or Visual Studio Code. Don't use a word processor such as Word, because it changes quote marks and spacing.

Save the file with a name ending in `.yaml`, in UTF-8 encoding. Most editors do this by default.

### 2.1 The basics

- A **label** is followed by a colon and a space, then its value: `election: 2026 Victorian State Election`
- An item in a **list** starts with a hyphen and a space: `- SMITH, Jane`
- **Indentation** shows what belongs to what. Use spaces, never tabs. Two spaces for each level is the convention used in this guide.
- A **comment** starts with `#` and runs to the end of the line. Comments are for your own use: the program ignores them, and they don't appear in the published draw file. For anything readers should see, use a note (section 6.5).

### 2.2 When to use quotes

You usually don't need quotes. Every value is read as text, exactly as written.

Put a value in double quotes (`"..."`) if it:

- contains a colon followed by a space (`: `)
- contains a space followed by `#`
- starts with any character other than a letter or a number

Inside double quotes, write a double quote as `\"` and a backslash as `\\`.

If a value needs quotes and doesn't have them, the program says so and gives the line number.

## 3. The structure of a draw request

A draw request has four sections. They can be in any order, but this order is the usual one:

```yaml
election: ...
prepared_from: ...
seed:
  ...
draws:
  ...
```

| Section | What it holds |
| --- | --- |
| `election` | The name of the election. |
| `prepared_from` | Where the entries came from, and when. |
| `seed` | The seed sources, and when each value will be taken. |
| `draws` | Every draw to be made, each with its entries. |

All four are required.

## 4. Election details

```yaml
election: 2026 Victorian State Election
prepared_from: Nominations at the close of nominations, 9 November 2026, 12 noon
```

- `election`: the election's name as it should appear on the published draw file. For a by-election, include the seat, for example `2027 Werribee District By-election`.
- `prepared_from`: a short description of where the entries came from and when, so that anyone reading the published draw file knows what it was based on.

## 5. Seed sources

The `seed` section names the **seed sources** that the draw will use, and when each value will be taken. List each source on its own line. Include at least one source. Using several is recommended, because the seed then stays unpredictable as long as any one of them does.

```yaml
seed:
  nist: 2026-11-09 16:00
  drand: 2026-11-09 16:00
  ethereum: 2026-11-09 16:00
  bitcoin: 975140
```

| Label | Source | What to write |
| --- | --- | --- |
| `nist` | NIST Randomness Beacon | The date and time at which the value is taken. |
| `nist_window_minutes` | NIST Randomness Beacon | Optional. How many minutes to wait for a valid NIST value before leaving NIST out. From 1 to 1440. If you leave it out, it is 15. |
| `drand` | drand | The date and time at which the value is taken. |
| `ethereum` | Ethereum | The date and time at which the value is taken. |
| `bitcoin` | Bitcoin | The number of the Bitcoin block whose value is used. |
| `manual` | A public manual draw | The date and time of the draw. See section 5.4. |
| `manual_form` | A public manual draw | Required with `manual`. The VEC's description of the draw. See section 5.4. |

Leave out any source you aren't using. Each source can be listed only once, and the sources can be in any order.

All the draws in a request share the same seed sources. Each draw still gets its own, independent order.

### 5.1 Dates and times

Write every date and time as **Melbourne local time**, in the form `YYYY-MM-DD HH:MM`, using the 24-hour clock. For example, 4 pm on 9 November 2026 is `2026-11-09 16:00`.

Melbourne local time means the time shown on clocks in Melbourne on that day. Don't add a time zone. The program works out whether daylight saving applies, from the computer's own time zone information, and records the exact time in the published draw file. Its check lists each time as it will be recorded, so you can confirm it.

On the two days a year when the clocks change, some times are not allowed:

- **First Sunday in October:** clocks go forward from 2:00 am to 3:00 am, so times from `02:00` to `02:59` don't exist.
- **First Sunday in April:** clocks go back from 3:00 am to 2:00 am, so times from `02:00` to `02:59` happen twice.

The program rejects these times.

### 5.2 Choosing the times

Every time must be **after** the published draw file will be published. If a value already exists when the published draw file is published, someone could have known it in advance, and the draw could not be shown to be fair. Allow enough time to prepare, check and publish the published draw file, and for candidates and parties to check their entries.

### 5.3 Choosing the Bitcoin block number

Bitcoin blocks are numbered in order, and a new block is added about every 10 minutes. Choose the number of a block that **will not yet exist** when the published draw file is published.

To choose it, find the current block number on any public Bitcoin block explorer, then add the number of 10-minute periods until the time you want, plus a margin. For example, if the current block is 975,090 and the draw is planned for about eight hours from now, add about 48 blocks, giving 975,138, and round up to 975,140. Write the number without commas.

The time at which a given block appears can't be predicted exactly. It may arrive earlier or later than planned, so allow some margin either way.

The program warns you if the block already exists when it checks your request. To do so, it asks a Bitcoin provider on the internet for the newest block. If the computer isn't connected, there is no warning, so check the newest block number yourself.

### 5.4 A public manual draw

A seed source can also be a **public manual draw**: numbers drawn by hand in public, for example balls from a barrel, or a lottery's published result. Nobody can get these numbers from the internet, so whoever runs the draw types them in, separated by commas, such as `7, 23, 31`.

```yaml
seed:
  manual: 2026-11-09 15:00
  manual_form: 10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn
  bitcoin: 975140
```

- `manual` is the date and time of the draw, written as in section 5.1.
- `manual_form` is the VEC's description of the draw: what is drawn, how many numbers, and in what order they are written. It is recorded in the published draw file, so everyone knows in advance what will be drawn.

The program doesn't check the description, or whether the numbers fit it. It only checks that the numbers typed in are whole numbers separated by commas. The VEC decides the form of the draw, how much randomness it gives, when it is held, and what happens if it can't be completed, and sets these out in its own procedure.

## 6. Draws

Under `draws`, list each draw by name, with its entries as a list beneath it. A draw that has a note is written slightly differently (section 6.5).

```yaml
draws:
  Albert Park District:
    - BOLGER, Colleen (Victorian Socialists)
    - DRAGWIDGE, Georgie
    - COOK, Andrew (Liberal Party of Australia - Victorian Division)
  Eastern Victoria Region, groups:
    - Liberal / The Nationals
    - Animal Justice Party
    - Unnamed group (PITT, Ant; COXALL, Kate)
```

### 6.1 Draw names

- A draw's name is free text: write whatever identifies the draw clearly, such as `Albert Park District`.
- Each draw name must be different from every other draw name in the draw request. Names are compared as entries are (section 6.3), so two names that differ only in capitals or accents count as the same, and the program reports an error.
- The name is part of what decides the draw's order, so it can't be changed once the published draw file is published.

### 6.2 Entries

- An entry is free text, on one line. Write it exactly as it should appear in the draw result, which is usually as it will appear on the ballot paper. The program doesn't interpret it.
- What an entry contains, such as whether it includes a party, is for the VEC to decide for each election. For suggestions, see the [style guide](03-Style-guide.md).
- Entries can be in any order. The program sorts them into a fixed order before the draw, so the order you write them in makes no difference to the draw result.
- Each draw must have at least one entry. A draw with one entry is allowed: the draw result shows that entry in position 1.

### 6.3 Entries that look the same

Within a draw, every entry must be different. If two entries would be the same text, add something to tell them apart. For example, if two candidates in one district are both named `SMITH, John` and neither has a party, add something that distinguishes them, such as their locality as shown on the nomination:

```yaml
    - SMITH, John (Ballarat)
    - SMITH, John (Sebastopol)
```

Otherwise nobody could tell from the draw result which of them came first.

Entries are compared after tidying (see section 7), and without regard to capitals or accents. So `SMITH, John` and `Smith, John` count as the same entry. If two entries in a draw are the same in this sense, the program reports an error, and the draw request can't be used until one of them is changed.

### 6.4 The draw result

For each draw, the draw result lists its entries in the order drawn, numbered from 1. What each position means, such as a place on the ballot paper or a group letter, depends on the draw.

### 6.5 Notes

A draw can have a **note**: free text for anything a reader of the published draw file should know about the draw. A note has no effect on the draw.

To add a note, write `note:` and `entries:` under the draw's name, with the entries listed under `entries:`:

```yaml
draws:
  Narracan District:
    note: The 2022 election failed after a candidate died. These are the candidates at the supplementary election on 28 January 2023.
    entries:
      - ABELMAN, Michael (Liberal Democrats)
      - BLACKWELL, Leonie (Freedom Party of Victoria)
```

A draw without a note can be written either way: with its entries directly under its name, as in the other examples in this guide, or under `entries:`.

A note is one line of text. It appears in the published draw file exactly as written, after tidying.

## 7. How the program tidies your draw request

When it makes the published draw file, the program:

- removes spaces at the start and end of every value, and replaces two or more spaces in a row with one
- stores letters with accents in one standard way, so text that looks the same is the same
- sorts the draws, and the entries in each draw, into a fixed order
- puts the seed sources in a fixed order
- converts the seed times to an exact form that includes the offset from Coordinated Universal Time
- writes out every setting that has a default, such as the NIST window
- writes `nist_window_minutes` as `window_minutes`, and `manual_form` as `form`, under their sources
- adds the method, the version of the draw program, and each draw's draw seed
- leaves out your comments, but keeps your notes

It also writes the fingerprint file. It never changes the spelling of an entry, a draw name or a note.

Some characters are errors, not tidied, because they can't be seen or can be mistaken for others:

- tabs and line breaks inside a value
- other control characters
- space characters other than the ordinary space, such as the non-breaking space
- invisible formatting characters, such as the zero-width space

These often come in when text is copied from a spreadsheet, a word processor or a web page. The program gives the line and column of each one. Delete the character and type an ordinary space, or nothing, in its place.

For exactly what the published draw file contains, see [The published draw file](04-The-published-draw-file.md).

## 8. Checking your draw request

Run the draw program's check on your draw request before anything is published (see [Running the draw](06-Running-the-draw.md#4-checking-the-draw-request), section 4). It reports every problem at once, each with its line number, so you can fix them all in one pass. A draw request with any error can't be used.

The check also shows:

- **Totals:** the number of draws, and the number of entries in each. Compare them with what you expect: for example, 88 district draws at a general election, or one draw at a by-election.
- **Warnings:** a seed time that has already passed, or a Bitcoin block that already exists. Choose a later time or block number before publishing. There is no warning about the time of a public manual draw: its timing is for the VEC to manage.

The program can't tell whether an entry is spelt correctly, or whether it is in the right draw. Candidates and parties check their own entries once the published draw file is published.

## 9. A complete example

This is the draw request for the 2026 Nepean District by-election, with illustrative seed sources. It is Appendix C of the [style guide](03-Style-guide.md#appendix-c-full-example-the-2026-nepean-district-by-election), which explains where it came from. The published draw file made from it is shown in [The published draw file](04-The-published-draw-file.md#3-a-complete-example).

```yaml
# Draw request for the 2026 Nepean District by-election.
# Example only: the seed sources are illustrative.
election: 2026 Nepean District By-election
prepared_from: VEC Nepean District by-election results page, first preference results

seed:
  nist: 2026-04-10 13:00
  drand: 2026-04-10 13:00
  ethereum: 2026-04-10 13:00
  bitcoin: 944417

draws:
  Nepean District:
    - ANGELICO, Peter (Libertarian)
    - HEALY, Sianan (The Greens)
    - HERCUS, Darren (Pauline Hanson's One Nation)
    - HUTCHISON, Tracee
    - MARSH, Anthony (Liberal)
    - SMITH, Reade (Affordable Housing Now – Sustainable Australia Party)
    - THOMPSON, Renee (Legalise Cannabis)
    - WILDE, Milton (End Mass Immigration – Reform AU)
```

For complete draw requests for a general election, see Appendices [A](03-Style-guide.md#appendix-a-full-example-the-2022-state-election) (2022) and [B](03-Style-guide.md#appendix-b-full-example-the-2026-state-election) (2026) of the style guide.

## 10. Checklist

Before you hand over a draw request, confirm that:

- [ ] `election` and `prepared_from` are filled in
- [ ] every seed time is in Melbourne local time and after the planned publishing time
- [ ] any Bitcoin block number is for a block that won't exist when the published draw file is published
- [ ] any public manual draw has its `manual_form`, as set out in the VEC's procedure for the draw
- [ ] every draw needed is listed, with a clear name
- [ ] every entry is in the right draw, written as it is to appear in the draw result
- [ ] no two entries in a draw are the same
- [ ] the program's check reports no errors, and its totals match what you expect
