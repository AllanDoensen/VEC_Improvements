# Writing the draw request

This guide is for the staff who prepare a ballot draw. It explains how to write the **draw request**: the file you write, which names the election, the draws and their entries, and the seed sources. The terms used here are defined in the [overview](01-Overview.md#4-key-terms).

For how the draw works as a whole, see the [overview](01-Overview.md).

## 1. What the draw request is

The draw request is a plain text file that you write, or that is exported from the nominations records and then completed by hand. It holds only facts and decisions:

- which election it is
- which seed sources will be used, and when their values will be taken
- the **draws** to be made: each with a name, and a list of the **entries** to be put in order

An entry is any line of text: a candidate's name, a candidate's name with their party, a group's name, or anything else to be drawn. The draw program does not interpret it. It puts the entries of each draw in a random order, and records that order in the **draw result**.

You don't need to put anything in order, and you don't calculate anything. The draw program checks your draw request and turns it into the **published draw file**, and works out its **fingerprint**. The VEC publishes both before the draw. You never edit the published draw file yourself.

## 2. The format

The draw request is written in YAML, a simple text format made of labels, values and lists. You can write it in any plain text editor, such as Notepad or Visual Studio Code. Don't use a word processor such as Word, because it changes quote marks and spacing.

Save the file with a name ending in `.yaml`, in UTF-8 encoding. Most editors do this by default.

### 2.1 The basics

- A **label** is followed by a colon and a space, then its value: `election: 2026 Victorian State Election`
- An item in a **list** starts with a hyphen and a space: `- SMITH, Jane`
- **Indentation** shows what belongs to what. Use spaces, never tabs. Two spaces for each level is the convention used in this guide.
- A **comment** starts with `#` and runs to the end of the line. The program ignores comments, so you can use them for your own notes.

### 2.2 When to use quotes

You usually don't need quotes. Every value is read as text, exactly as written.

Put a value in double quotes (`"..."`) if it:

- contains a colon followed by a space (`: `)
- contains a space followed by `#`
- starts with any character other than a letter or a number

Inside double quotes, write a double quote as `\"` and a backslash as `\\`.

If a value needs quotes and doesn't have them, the program says so and gives the line number.

## 3. The structure of a draw request

A draw request has four sections, in this order:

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
  bitcoin: 980200
```

| Label | Source | What to write |
| --- | --- | --- |
| `nist` | NIST Randomness Beacon | The date and time at which the value is taken. |
| `nist_window_minutes` | NIST Randomness Beacon | Optional. How many minutes to wait for a valid NIST value before leaving NIST out. From 1 to 1440. If you leave it out, it is 15. |
| `drand` | drand | The date and time at which the value is taken. |
| `ethereum` | Ethereum | The date and time at which the value is taken. |
| `bitcoin` | Bitcoin | The number of the Bitcoin block whose value is used. |

Leave out any source you aren't using. Each source can be listed only once.

All the draws in a request share the same seed sources. Each draw still gets its own, independent order.

### 5.1 Dates and times

Write every date and time as **Melbourne local time**, in the form `YYYY-MM-DD HH:MM`, using the 24-hour clock. For example, 4 pm on 9 November 2026 is `2026-11-09 16:00`.

Melbourne local time means the time shown on clocks in Melbourne on that day. Don't add a time zone. The program works out whether daylight saving applies and records the exact time in the published draw file.

On the two days a year when the clocks change, some times are not allowed:

- **First Sunday in October:** clocks go forward from 2:00 am to 3:00 am, so times from `02:00` to `02:59` don't exist.
- **First Sunday in April:** clocks go back from 3:00 am to 2:00 am, so times from `02:00` to `02:59` happen twice.

The program rejects these times.

### 5.2 Choosing the times

Every time must be **after** the published draw file will be published. If a value already exists when the published draw file is published, someone could have known it in advance, and the draw could not be shown to be fair. Allow enough time to prepare, check and publish the published draw file, and for candidates and parties to check their entries.

### 5.3 Choosing the Bitcoin block number

Bitcoin blocks are numbered in order, and a new block is added about every 10 minutes. Choose the number of a block that **will not yet exist** when the published draw file is published.

To choose it, find the current block number on any public Bitcoin block explorer, then add the number of 10-minute periods until the time you want, plus a margin. For example, if the current block is 980,150 and the draw is planned for about eight hours from now, add about 48 blocks, giving 980,198, and round up to 980,200. Write the number without commas.

The time at which a given block appears can't be predicted exactly. It may arrive earlier or later than planned, so allow some margin either way.

The program warns you if the block already exists when it checks your request.

## 6. Draws

Under `draws`, list each draw by name, with its entries as a list beneath it.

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
- Each draw name must be different from every other draw name in the request.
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

Entries are compared after tidying (see section 7), and without regard to capitals or accents. So `SMITH, John` and `Smith, John` count as the same entry.

### 6.4 The draw result

For each draw, the draw result lists its entries in the order drawn, numbered from 1. What each position means, such as a place on the ballot paper or a group letter, depends on the draw.

## 7. How the program tidies your draw request

When it makes the published draw file, the program:

- removes spaces at the start and end of every value, and replaces two or more spaces in a row with one
- stores letters with accents in one standard way, so text that looks the same is the same
- sorts the draws, and the entries in each draw, into a fixed order
- converts the seed times to an exact form that includes the time zone
- adds the version of the draw method

It never changes the spelling of an entry or a draw name. Tabs and line breaks inside a value are errors, not tidied.

## 8. Checking your draw request

Run the draw program's check on your draw request before anything is published. It reports every problem at once, each with its line number, so you can fix them all in one pass. A draw request with any error can't be used.

The check also shows:

- **Totals:** the number of draws, and the number of entries in each. Compare them with what you expect: for example, 88 district draws at a general election, or one draw at a by-election.
- **Warnings:** a seed time that has already passed, or a Bitcoin block that already exists. Choose a later time or block number before publishing.

The program can't tell whether an entry is spelt correctly, or whether it is in the right draw. Candidates and parties check their own entries once the published draw file is published.

## 9. A complete example

For complete requests for a general election, see [Appendix A](#appendix-a-full-example-the-2022-state-election) (2022) and [Appendix B](#appendix-b-full-example-the-2026-state-election) (2026). For a real by-election, see [Appendix C](#appendix-c-full-example-the-2026-nepean-district-by-election) (Nepean, 2026). The short example below is for a made-up by-election.

```yaml
# Draw request for the 2027 Werribee District by-election.
election: 2027 Werribee District By-election
prepared_from: Nominations at the close of nominations, 3 March 2027, 12 noon

seed:
  nist: 2027-03-03 16:00
  drand: 2027-03-03 16:00
  bitcoin: 990500

draws:
  Werribee District:
    - NGUYEN, Linh (Example Party)
    - BROWN, Sam
    - O'CONNOR, Aoife (Another Example Party)
```

This by-election, and the names, parties and block number in it, are made up.

## 10. Checklist

Before you hand over a draw request, confirm that:

- [ ] `election` and `prepared_from` are filled in
- [ ] every seed time is in Melbourne local time and after the planned publishing time
- [ ] any Bitcoin block number is for a block that won't exist when the published draw file is published
- [ ] every draw needed is listed, with a clear name
- [ ] every entry is in the right draw, written as it is to appear in the draw result
- [ ] no two entries in a draw are the same
- [ ] the program's check reports no errors, and its totals match what you expect

## Appendix A. Full example: the 2022 state election

### A.1 About this example

This is a complete draw request for the 2022 Victorian state election, written in the style suggested in the [style guide](03-Style-guide.md). It has 101 draws: one for each of the 88 districts, a groups draw for each of the 8 regions, and an ungrouped candidates draw for the 5 regions that had ungrouped candidates. It was made from the candidate lists the VEC published, so it shows what a full request looks like at the scale of a general election.

- **Entries** are as the VEC published them, listed in alphabetical order. A request can be in any order.
- **Two groups have no name.** Each is written as `Unnamed group`, with its candidates in brackets (style guide, section 4.2).
- **Narracan District** lists the candidates at the supplementary election held on 28 January 2023, because the 2022 election there failed after a candidate died. A comment in the file says so.
- **The seed sources are illustrative.** No verifiable draw was held in 2022. The times are 4 pm on Friday 11 November 2022, the afternoon the VEC held its ballot draws, after nominations closed at noon. [1] The Bitcoin block is the first one mined after that time. drand is left out, because the drand service this method uses started in August 2023.

### A.2 The draw request

```yaml
# Draw request for the 2022 Victorian state election.
# Example only: the seed sources are illustrative.
election: 2022 Victorian State Election
prepared_from: VEC 2022 results pages (first preference tables), checked against the VEC's 2022 district results spreadsheet; groups from each region's votes received spreadsheet

seed:
  nist: 2022-11-11 16:00
  ethereum: 2022-11-11 16:00
  bitcoin: 762664

draws:
  Albert Park District:
    - ANTUNOVIC, Elizabeth (Freedom Party of Victoria)
    - BRADEA, Viorel (Family First Victoria)
    - DRAGWIDGE, Georgie
    - SAMIOTIS, Kim (Australian Greens)
    - SHERSON, Lauren (Liberal)
    - SMART, Lance (Liberal Democrats)
    - TAYLOR, Nina (Australian Labor Party - Victorian Branch)
    - WESTWOOD, Cassandra (Animal Justice Party)
  Ashwood District:
    - BAKER, Norman F. (Freedom Party of Victoria)
    - DOYLE, Michael
    - FREGON, Matt (Australian Labor Party - Victorian Branch)
    - GEYER, Keith (Family First Victoria)
    - GRIFFITHS, Milton (Animal Justice Party)
    - JUDAH, Asher (Liberal)
    - MORGAN, Peter (Australian Greens)
    - SALOUMI, Lynnette
  Bass District:
    - BROWN, Aaron (Liberal)
    - BUGBIRD, Callum (Australian Greens)
    - CRUGNALE, Jordan (Australian Labor Party - Victorian Branch)
    - EDWARDS, Meg
    - JOBE, Jeni
    - MOUSELLIS, Elly (Animal Justice Party)
    - MUNDAY, Marcus (Freedom Party of Victoria)
    - O'NEILL, Mark (Labour DLP)
    - TESSARI, Brett (The Nationals)
    - VERHAGEN, Martin (Family First Victoria)
  Bayswater District:
    - COOMBES, Gary (Family First Victoria)
    - DOLAN, Thomas (Labour DLP)
    - FIELD, Chris (Freedom Party of Victoria)
    - HEAP, Ashley (Legalise Cannabis Victoria)
    - MACKALLAH, Chloe
    - SIRNINGER RANKIN, Nadia (Australian Greens)
    - TAYLOR, Jackson (Australian Labor Party - Victorian Branch)
    - WAKELING, Nick (Liberal)
    - WORMALD, Alyssa (Animal Justice Party)
  Bellarine District:
    - CARDILINI, Adam (Animal Justice Party)
    - FENTON, Sarah
    - GRIGAU, Donnie (Liberal)
    - MANUELL, Guy (Family First Victoria)
    - MARCHANT, Alison (Australian Labor Party - Victorian Branch)
    - MUSE, Kylee (Freedom Party of Victoria)
    - RITCHIE, Brett Anthony (Derryn Hinch's Justice Party)
    - SEMMENS, Rachel (Australian Greens)
    - TAYLOR, Brendan (Angry Victorians Party)
  Benambra District:
    - BRADY, Luke (Australian Greens)
    - FUERY, Mike (Animal Justice Party)
    - HAWKINS, Jacqui
    - O'BRIEN, Adrian James (Freedom Party of Victoria)
    - ROSSITER, Dean (Liberal Democrats)
    - STRATTON, Janelle (Family First Victoria)
    - TAIT, Mark (Australian Labor Party - Victorian Branch)
    - TILLEY, Bill (Liberal)
  Bendigo East District:
    - ALLAN, Jacinta (Australian Labor Party - Victorian Branch)
    - KEETELAAR, Evelyn (Family First Victoria)
    - LAURIE, James
    - McLELLAND-HOWE, Vyonne (Animal Justice Party)
    - MIHAIL, Ben (Pauline Hanson's One Nation)
    - SCHADE, Darin (Liberal)
    - TOLHURST, Michael James (Australian Greens)
  Bendigo West District:
    - BANSEMER, Matt
    - EDWARDS, Maree (Australian Labor Party - Victorian Branch)
    - MAXWELL, Victoria (Animal Justice Party)
    - NUSKE, Marilyn
    - PRICE, Ken (Liberal)
    - SEARLE, James (Australian Greens)
    - SERPELL, Steve (Family First Victoria)
    - TAYLOR, Wayne (Legalise Cannabis Victoria)
    - WOOLLEY, Richard James (Freedom Party of Victoria)
  Bentleigh District:
    - GALLI-MCROSTIE, Alana (Australian Greens)
    - GNIESLAW, Simon
    - HARRIS, David (Animal Justice Party)
    - RYAN, Paul (Family First Victoria)
    - STAIKOS, Nick (Australian Labor Party - Victorian Branch)
    - TAYLOR-HAYNES, Debbie (Liberal)
  Berwick District:
    - BATTIN, Brad (Liberal)
    - DOLHEGUY, Katherine (Animal Justice Party)
    - HAUPT, Kerry (Freedom Party of Victoria)
    - PERRY, Hayley (Australian Greens)
    - van der HORST, Joel (Family First Victoria)
    - ZAVEER, Malik (Australian Labor Party - Victorian Branch)
  Box Hill District:
    - DEAN, Paul (Labour DLP)
    - FOLLONI, Sebastian (Animal Justice Party)
    - HAMER, Paul (Australian Labor Party - Victorian Branch)
    - LISTON, Cameron
    - ONG, Gary (Family First Victoria)
    - RIERA, Alicia (Freedom Party of Victoria)
    - SHAN, Joanne (Australian Greens)
    - TSENG, Wayne
    - WERNER, Nicole Ta-Ei (Liberal)
  Brighton District:
    - CASLEY, John Tiger
    - CRAWFORD, Louise (Australian Labor Party - Victorian Branch)
    - DEKIERE, Sarah (Australian Greens)
    - FREDERICO, Felicity
    - GIBSON, Sally
    - NEWBURY, James (Liberal)
    - SCIOLA, Nick (Family First Victoria)
    - TIMMS, Allan L.
    - WALKER, Alicia (Animal Justice Party)
  Broadmeadows District:
    - AGUILUS, Joe (Australian Greens)
    - DUZOVA, Baris (Liberal)
    - ELMUSTAPHA, Mohamad
    - FEILD, Candace (Animal Justice Party)
    - HASSAN, Omar (Victorian Socialists)
    - HUYBREGTS, Arie
    - MATTHEWS-WARD, Kathleen (Australian Labor Party - Victorian Branch)
    - SUTTER, Ben (Fiona Patten's Reason Party)
    - TAM, Bienne (Family First Victoria)
  Brunswick District:
    - EVANS, Shea (Fiona Patten's Reason Party)
    - HELOU, Anthony
    - JIMENEZ, Nahui (Victorian Socialists)
    - LAMARCHE-BEAUCHESNE, Rachel (Animal Justice Party)
    - NGUYEN, Minh Quan (Liberal)
    - READ, Tim (Australian Greens)
    - SHAKER, Lilian Sabry (Family First Victoria)
    - TAYLOR, Kenneth Charles
    - WILLIAMS, Mike (Australian Labor Party - Victorian Branch)
  Bulleen District:
    - GUY, Matthew (Liberal)
    - JAFARI, Elnaz (Animal Justice Party)
    - PATRIKIOS, Voula (Freedom Party of Victoria)
    - ROGERS, Ian (Australian Labor Party - Victorian Branch)
    - SABHLOK, Sanjeev
    - STAFFORD, Kellie (Australian Greens)
    - STOKES, Jason (Family First Victoria)
    - VINCENT, David
  Bundoora District:
    - BROOKS, Colin (Australian Labor Party - Victorian Branch)
    - HOLGATE, Bella (Animal Justice Party)
    - JONES, Ethan (Family First Victoria)
    - KOELMEYER, Eric
    - LU, Andrew (Freedom Party of Victoria)
    - O'BRIEN, Julie (Australian Greens)
    - TOMAR, Sahil (Liberal)
  Carrum District:
    - BUCHANAN, Bec (Liberal)
    - CAMERON, Jeremy (Family First Victoria)
    - EREVNIDIS, Georgia (Freedom Party of Victoria)
    - KILKENNY, Sonya (Australian Labor Party - Victorian Branch)
    - LILLICO, Jayde (Australian Greens)
    - MACGREGOR OWEN, Taylor (Animal Justice Party)
    - WILLIS, Damian
  Caulfield District:
    - ABELMAN, Michael (Liberal Democrats)
    - EDWELL, Lynne (Family First Victoria)
    - HAREL, Lior (Australian Labor Party - Victorian Branch)
    - IAMPOLSKI, Rachel (Australian Greens)
    - KALTMANN, Nomi
    - MYERSON, Asher (Animal Justice Party)
    - SOUTHWICK, David (Liberal)
  Clarinda District:
    - HASTINGS, Karen (Family First Victoria)
    - LITCHFIELD, Sue (Animal Justice Party)
    - MOFFETT, Jessamine (Australian Greens)
    - RICHARDSON, Anthony (Liberal)
    - TAK, Meng Heang (Australian Labor Party - Victorian Branch)
    - VO, Hung
    - WHITE, Caroline
    - WOLFE, Steve (Freedom Party of Victoria)
  Cranbourne District:
    - BRENNAN, Gwynne (Animal Justice Party)
    - HANSEN, Gerardine Frances (Freedom Party of Victoria)
    - HARVEY, Bradley (Family First Victoria)
    - NORTON, Chris (Labour DLP)
    - PHILPOTT, Peter Bernard (Derryn Hinch's Justice Party)
    - RAGUPATHY, Ravi
    - RICHARDS, Pauline (Australian Labor Party - Victorian Branch)
    - SINGH, Jagdeep (Liberal)
    - VEMPATI, Kiran (Australian Greens)
  Croydon District:
    - de WIT, Sophia (Labour DLP)
    - GRASSO, Sorina (Australian Labor Party - Victorian Branch)
    - HODGETT, David (Liberal)
    - McDONALD-ECKERSALL, Harley (Animal Justice Party)
    - NEBAUER, Dan (Family First Victoria)
    - POWELL, Brendan (Australian Greens)
  Dandenong District:
    - BROADLEY, Karen (Liberal)
    - HARMSE, Audrey (Family First Victoria)
    - KIRWAN, Matthew (Australian Greens)
    - KLOP, Andrew (Animal Justice Party)
    - LEVCHENKO, Anthony (Freedom Party of Victoria)
    - TURNER, Tham (Liberal Democrats)
    - WILLIAMS, Gabrielle (Australian Labor Party - Victorian Branch)
  Eildon District:
    - BOND, Chloe (Animal Justice Party)
    - CORDNER HUNT, Kammy
    - JUDD, Jane (Australian Labor Party - Victorian Branch)
    - LACEY, Tim (Family First Victoria)
    - McLEISH, Cindy (Liberal)
    - MIKELSONS, Wil (Australian Greens)
    - RUSIC, Joshua (Freedom Party of Victoria)
    - THORNTON, Robert
  Eltham District:
    - GRIMES, Alex (Australian Greens)
    - KARIMI, Leila (Labour DLP)
    - MARSHALL, Catriona (Animal Justice Party)
    - McCLINTOCK, Jason (Liberal)
    - STUBLEY, Hugh (Family First Victoria)
    - WARD, Vicki (Australian Labor Party - Victorian Branch)
  Essendon District:
    - BARONESSA, Angelo (Liberal)
    - DADICH, Daniel Nair (Victorian Socialists)
    - HOPE, Nicholas (Fiona Patten's Reason Party)
    - MUIR, Margaret (Family First Victoria)
    - PEARSON, Danny (Australian Labor Party - Victorian Branch)
    - PRENTIS, Jared (Australian Greens)
    - WILLIAMS, Gayle (Animal Justice Party)
    - WRIGHT, David (Freedom Party of Victoria)
  Eureka District:
    - BANWELL, Mark William
    - GARCIA, Adrian (Family First Victoria)
    - GIAMPAOLO, Anthony Joseph (Freedom Party of Victoria)
    - McCOLL, Sam (Australian Greens)
    - MORRISON, Wendy (Animal Justice Party)
    - RAY, Michael
    - REID, Nicola
    - RICKARD, Tabitha (Labour DLP)
    - SETTLE, Michaela (Australian Labor Party - Victorian Branch)
    - TATCHELL, Paul (Liberal)
  Euroa District:
    - BACHELOR, Paul (Family First Victoria)
    - BENNETT, James (Australian Greens)
    - CLEELAND, Annabelle (The Nationals)
    - HADDOCK, Elaine (Animal Justice Party)
    - HEARN, Brad (Liberal)
    - ROWBOTHAM, Raymond Mark (Freedom Party of Victoria)
    - TOUGH, Angela (Australian Labor Party - Victorian Branch)
  Evelyn District:
    - DE FRANCESCO, Nat
    - DE FRANCESCO, Rosalie
    - DENT, Lorna (Australian Labor Party - Victorian Branch)
    - DOBSON, Jeanette (Family First Victoria)
    - HEALD, Jan (Animal Justice Party)
    - HENLEY, Andrew (Australian Greens)
    - VALLENCE, Bridget (Liberal)
  Footscray District:
    - HALL, Katie (Australian Labor Party - Victorian Branch)
    - JOESIKA, Emete (Liberal)
    - JORQUERA, Jorge (Victorian Socialists)
    - MANSOURI JAJAEE, Shohre (Animal Justice Party)
    - MUIR, Russell (Family First Victoria)
    - PEREYRA, Elena (Australian Greens)
    - WILLIAMS, Alan (Labour DLP)
  Frankston District:
    - ABRAHAM, Chrysten (Liberal Democrats)
    - BERGWERF, Darren Paul
    - BROWN, Richard (Family First Victoria)
    - EDBROOKE, Paul (Australian Labor Party - Victorian Branch)
    - GREEN, Emily (Australian Greens)
    - JOHNSTON, Elizabeth (Animal Justice Party)
    - KELSALL, Henry
    - O'REILLY, Michael (Liberal)
    - SURIC, Dragan (Freedom Party of Victoria)
  Geelong District:
    - BENNETT-HULLIN, James (Liberal)
    - CARR, Angela
    - COUZENS, Christine (Australian Labor Party - Victorian Branch)
    - JUHASZ, Stephen
    - MOTTA, Bob (Animal Justice Party)
    - PARKER-HILL, Madeleine (Family First Victoria)
    - SMITH, Aleisha (Australian Greens)
  Gippsland East District:
    - BARNES, Ed (Freedom Party of Victoria)
    - BULL, Tim (The Nationals)
    - COURT, Sally (Animal Justice Party)
    - FECHNER, Carl John (Family First Victoria)
    - LING, Nissa (Australian Greens)
    - MUIR, Ricky (Shooters, Fishers & Farmers Vic)
    - RICHARDSON, Stephen (Australian Labor Party - Victorian Branch)
  Gippsland South District:
    - ESLER, Clay
    - FURLONG, Paul (Family First Victoria)
    - JEGES, Helen (Animal Justice Party)
    - NEWNHAM, Angela (Freedom Party of Victoria)
    - O'BRIEN, Danny (The Nationals)
    - RYAN, Denise (Australian Labor Party - Victorian Branch)
    - TIZIANI-SIMPSON, Jay (Australian Greens)
  Glen Waverley District:
    - ANGUS, Neil (Liberal)
    - HANCE, Maddy (Animal Justice Party)
    - HARRIS, Joyce Maree (Freedom Party of Victoria)
    - HUISMAN, Kristeen (Family First Victoria)
    - MARSH, Scott (Labour DLP)
    - MULLAHY, John (Australian Labor Party - Victorian Branch)
    - PARTRIDGE, Steph (Australian Greens)
  Greenvale District:
    - BENGTSSON, Maria (Family First Victoria)
    - ERCIYAS, Fatma
    - FURINA, Rosanna (Animal Justice Party)
    - GHANI, Usman (Liberal)
    - SANTA-ISABEL, Cristina (Australian Greens)
    - STYLES, Lauren (Freedom Party of Victoria)
    - WALTERS, Iwan (Australian Labor Party - Victorian Branch)
    - YOLBULAN, Mutullah Can (Victorian Socialists)
  Hastings District:
    - BENSON, Janet Felicity (Freedom Party of Victoria)
    - de WIT, Camille (Labour DLP)
    - HUTTON, Briony (Liberal)
    - JACK, Tyson (Animal Justice Party)
    - MERCURIO, Paul (Australian Labor Party - Victorian Branch)
    - SABO, Tom (Family First Victoria)
    - SAUNDERS, Paul (Australian Greens)
    - WHITEHILL, Robert
  Hawthorn District:
    - BELL, Stratton (Labour DLP)
    - FUHRER, Faith (Animal Justice Party)
    - KENNEDY, John (Australian Labor Party - Victorian Branch)
    - LOWE, Melissa
    - PEPPARD, Richard (Liberal Democrats)
    - PESUTTO, John (Liberal)
    - SAVAGE, Nick (Australian Greens)
    - TRIANTAFILLIS, Ken (Family First Victoria)
  Ivanhoe District:
    - BIEBER, Emily (Australian Greens)
    - CARBINES, Anthony (Australian Labor Party - Victorian Branch)
    - HAYWARD, Sarah (Family First Victoria)
    - KHOURY, Bernadette (Liberal)
    - LANGDON, Craig
    - RISTEVSKI, Sonja (Animal Justice Party)
  Kalkallo District:
    - FRENCH, Callum John
    - LOWE, Frances (Animal Justice Party)
    - MONSALVE TOBON, Sergio (Victorian Socialists)
    - PAREL, Jimmy George
    - SANDHU, Smiley (New Democrats)
    - SAYER, Das (Family First Victoria)
    - SINGH, Bikram (Liberal)
    - SPENCE, Ros (Australian Labor Party - Victorian Branch)
    - UL MURTAZA, Muhammad Nisar (Australian Greens)
  Kew District:
    - CARTER, Jackie (Australian Greens)
    - DAVIS, Finlay
    - SCHOFIELD, Ruby (Animal Justice Party)
    - SEELEY, Ann (Family First Victoria)
    - SKELTON, Lucy (Australian Labor Party - Victorian Branch)
    - SULLIVAN, Kym
    - TORNEY, Sophie
    - WILSON, Jess (Liberal)
  Kororoit District:
    - BAUCH, Joh
    - BROWN, Zuzanna (Labour DLP)
    - CHANDOK, Jaz (New Democrats)
    - CHESTER, Ben (Australian Greens)
    - DIVITA, Katherine (Animal Justice Party)
    - FLETCHER, John (Liberal)
    - GIBSON, Belle (Victorian Socialists)
    - GRIGOROVITCH, Luba (Australian Labor Party - Victorian Branch)
    - MILUTINOVIC, Melanie (Family First Victoria)
  Lara District:
    - GARDNER, Courtney (Australian Greens)
    - GEORGE, Ella (Australian Labor Party - Victorian Branch)
    - HATHWAY, Sarah
    - KELLY, Peter (Animal Justice Party)
    - KREIN, Ralph (Liberal)
    - PAYNE, Max (Liberal Democrats)
    - RANKINE, Steve (Family First Victoria)
    - TAYLOR, Ash (Angry Victorians Party)
  Laverton District:
    - BAGHERI, Pouya (Animal Justice Party)
    - CONNOLLY, Sarah (Australian Labor Party - Victorian Branch)
    - DURZADA, Braishna (Australian Greens)
    - FRY, David (Family First Victoria)
    - PAREDES, Rufo
    - RAYMOND, Trent (Freedom Party of Victoria)
    - REDDY, Raja (Liberal)
    - ROBERTSON, Catherine (Victorian Socialists)
    - SONI, Gurneet (New Democrats)
    - WIRTH, Michael (Labour DLP)
  Lowan District:
    - COLEMAN, Robert (Family First Victoria)
    - ETHERTON, Richard (Angry Victorians Party)
    - KEALY, Emma (The Nationals)
    - LANE, Richard (Australian Greens)
    - MEAD, Amanda
    - MONAGHAN, Mick (Australian Labor Party - Victorian Branch)
    - RAMSAY, Tamasin (Animal Justice Party)
  Macedon District:
    - BARTON, Huntly
    - BERGMANN, Iris (Animal Justice Party)
    - BONANNO, Dominic (Liberal)
    - EVEZARD, Amanda (Pauline Hanson's One Nation)
    - McCORMACK, Chris (Family First Victoria)
    - McRAE McLEOD, Marley (Australian Greens)
    - SEDGMAN, Kerryn P. (Freedom Party of Victoria)
    - THOMAS, Mary-Anne (Australian Labor Party - Victorian Branch)
  Malvern District:
    - FULLER, Mitchell (Australian Greens)
    - NATALE, Darren (Australian Labor Party - Victorian Branch)
    - NATOLI, Amelia (Animal Justice Party)
    - O'BRIEN, Michael (Liberal)
    - SCHMIDT, Judy (Family First Victoria)
    - STEFANOPOULOS, Steve
  Melbourne District:
    - AL-SAIMARY, Laylah
    - BANGAAR, Rabin (Animal Justice Party)
    - BOLGER, Colleen (Victorian Socialists)
    - FOXWORTHY, Nicola (Fiona Patten's Reason Party)
    - JANSON, Michael (Family First Victoria)
    - PALACKALODY, George (Liberal)
    - SANDELL, Ellen (Australian Greens)
    - SMITH, Steven J. (Freedom Party of Victoria)
    - THISTLETON, Rebecca (Australian Labor Party - Victorian Branch)
  Melton District:
    - ADIN-JAMES, Fiona (Animal Justice Party)
    - ALP, Ashley (Labour DLP)
    - BINGHAM, Jarrod James
    - BIRCHALL, Ian
    - BLACKBORROW, Paul (Shooters, Fishers & Farmers Vic)
    - BRUNT, Richard (Family First Victoria)
    - CIAPPARA, Lucienne (Health Australia Party)
    - DOBRAN, Tony (Freedom Party of Victoria)
    - DONALD, Samantha Jane (Derryn Hinch's Justice Party)
    - KAUR, Jasleen (New Democrats)
    - McGHIE, Steve (Australian Labor Party - Victorian Branch)
    - MORRIS, Praise (Australian Greens)
    - PERERA, Jason Spencer
    - WATT, Graham (Liberal)
  Mildura District:
    - BENHAM, Jade (The Nationals)
    - BROUGHAM, Philippe John (Freedom Party of Victoria)
    - BRYMER, Sonia
    - CLEMENTS, Katie (Australian Greens)
    - CUPPER, Ali
    - MATHESON, Paul (Liberal)
    - MILNE, Glenn
    - SHARPE, Felicity (Labour DLP)
    - STRATTON, Brad (Family First Victoria)
    - ZAYN, Angylina (Animal Justice Party)
    - ZIGOURAS, Stella (Australian Labor Party - Victorian Branch)
  Mill Park District:
    - ANDERSON, Craig (Family First Victoria)
    - D'AMBROSIO, Lily (Australian Labor Party - Victorian Branch)
    - FILIPPOPOULOS, Andrew (Freedom Party of Victoria)
    - KEARNEY, Chris (Australian Greens)
    - SIMONS, Marcia (Animal Justice Party)
    - YAP, Paige (Liberal)
  Monbulk District:
    - BARNES, Veronica (Freedom Party of Victoria)
    - COLE, Craig
    - DE MARTINO, Daniela (Australian Labor Party - Victorian Branch)
    - FOLLONI, Leah (Animal Justice Party)
    - HIGGINS, David (Family First Victoria)
    - ORMSBY, Michael (Australian Greens)
    - SKELTON, Johanna
    - WARD, Gareth (Liberal)
  Mordialloc District:
    - ALBRECHT, Deborah (Freedom Party of Victoria)
    - LESSA, Daniel (Australian Greens)
    - LUM, Patrick (Family First Victoria)
    - O'DONNELL, Sarah
    - PEASE, Phillip (Liberal)
    - REID, Phil
    - RICHARDSON, Tim (Australian Labor Party - Victorian Branch)
    - VO, Chi (Animal Justice Party)
  Mornington District:
    - AGIRTAN, Jane
    - CREWTHER, Chris (Liberal)
    - FOWLER, Georgia (Australian Labor Party - Victorian Branch)
    - HAYWARD, Ross (Family First Victoria)
    - LARDNER, Kate
    - PETTITT, Paul (Freedom Party of Victoria)
    - SCHWEEN, Leonie (Animal Justice Party)
    - SINCLAIR, Harry (Australian Greens)
  Morwell District:
    - CAMERON, Martin (The Nationals)
    - CLARKE, Brendan (Family First Victoria)
    - GIBSON, Sharon
    - HARRIMAN, Dale (Liberal)
    - HICKEN, Allan (Pauline Hanson's One Nation)
    - HINE, Rochelle (Australian Greens)
    - LUND, Tracie
    - MAIDANA, Alex (Freedom Party of Victoria)
    - MAXFIELD, Kate (Australian Labor Party - Victorian Branch)
    - McAULIFFE, Jessica (Animal Justice Party)
    - PROCTOR, Lisa
    - SNELLING, David (Shooters, Fishers & Farmers Vic)
  Mulgrave District:
    - ANDREWS, Daniel (Australian Labor Party - Victorian Branch)
    - COOK, Ian
    - FOREMAN, Jane (Family First Victoria)
    - ISMA, Ezra J. D.
    - KING, Andrew
    - LEE, Howard
    - LIM, Robert (Australian Greens)
    - McLINDON, Aidan (Freedom Party of Victoria)
    - MOODY, Anne
    - MOULD, David (Animal Justice Party)
    - PIASTRINO, Michael (Liberal)
    - THEODOSSOPOULOU, Fotini
    - TOSCANO, Joseph
    - WOOD, Maree (Labour DLP)
  Murray Plains District:
    - BISH, Katia (Freedom Party of Victoria)
    - BROWNSTEIN, John (Australian Greens)
    - HURRELL, Damien (Australian Labor Party - Victorian Branch)
    - LEUNG, Glenys (Animal Justice Party)
    - MacPHERSON, Cameron (Family First Victoria)
    - OTTO, Andrea
    - WALSH, Peter (The Nationals)
  # The 2022 election failed after a candidate died. These are the candidates at the supplementary election on 28 January 2023.
  Narracan District:
    - ABELMAN, Michael (Liberal Democrats)
    - BLACKWELL, Leonie (Freedom Party of Victoria)
    - CLARKE, Brendan (Family First Victoria)
    - CRAM, Austin (Animal Justice Party)
    - DE WIT, Sophia Camille (Labour DLP)
    - FARNHAM, Wayne (Liberal)
    - HONEY, Ian
    - McCABE, Annemarie
    - MURPHY, Casey (Pauline Hanson's One Nation)
    - WEAVER, Alyssa (Australian Greens)
    - WOLFE, Tony
  Narre Warren North District:
    - CAPON, Stephen
    - DRAGAN, Timothy (Liberal)
    - ELKINS, Christine (Family First Victoria)
    - GARDNER, Sheree (Animal Justice Party)
    - MATULEC, Stephen (Liberal Democrats)
    - McLEAN, Laura (Australian Greens)
    - PARKER, Craig (Freedom Party of Victoria)
    - RUYTER, Monique (Shooters, Fishers & Farmers Vic)
    - WILSON, Belinda (Australian Labor Party - Victorian Branch)
    - ZMEGAC, Andrew (Labour DLP)
  Narre Warren South District:
    - BAKER-PEARCE, Tylere
    - GALLAGHER, Michael (Animal Justice Party)
    - HANSEN, Geoff (Freedom Party of Victoria)
    - HARVEY, Jacqueline (Family First Victoria)
    - MAAS, Gary (Australian Labor Party - Victorian Branch)
    - MOORE, Susanna (Australian Greens)
    - SAMUEL, Annette (Liberal)
    - SKROBO, Christine (Liberal Democrats)
  Nepean District:
    - AINSLIE, Charelle
    - ANGER, Steve
    - BRAYNE, Chris (Australian Labor Party - Victorian Branch)
    - DIJKMAN, Janny (Family First Victoria)
    - ENGELANDER, Pamela (Animal Justice Party)
    - GLEIXNER, Esther (Australian Greens)
    - GROTH, Sam (Liberal)
    - LEINE, Hank (Freedom Party of Victoria)
    - MILLER, Jay (Companions and Pets Party)
    - SKRUZNY, Cynthia (Labour DLP)
    - WOOLCOCK, Elizabeth
  Niddrie District:
    - CARROLL, Ben (Australian Labor Party - Victorian Branch)
    - GARCIA, Joanne (Family First Victoria)
    - GRAMMENOS, Georgia (New Democrats)
    - KRUSE, Holly (Labour DLP)
    - MAUGERI, Frank (Freedom Party of Victoria)
    - McGINNESS, Declan (Australian Greens)
    - MEILAK, Shannon (Animal Justice Party)
    - REICH, Brad (Victorian Socialists)
    - YOUHANA, Alan (Liberal)
  Northcote District:
    - ASHTON, Kathrine (Family First Victoria)
    - CAVE, Anthony (Liberal Democrats)
    - CLARKE, April (Fiona Patten's Reason Party)
    - GOME, Campbell (Australian Greens)
    - LARKIN, Kath (Victorian Socialists)
    - NTOUNI, Anastacia (Freedom Party of Victoria)
    - OSECKAS, Tim (Animal Justice Party)
    - THEOPHANOUS, Kat (Australian Labor Party - Victorian Branch)
    - TODHUNTER, Stewart (Liberal)
    - VERMA, Ashish
    - WHITEHEAD, Adrian
  Oakleigh District:
    - DIMOPOULOS, Steve (Australian Labor Party - Victorian Branch)
    - FABB, Loraine (Animal Justice Party)
    - GRIVOKOSTOPOULOS, Jim (Liberal)
    - HSIEH, Hsiang-Han (Australian Greens)
    - JACOBS, Anthony Charles (Freedom Party of Victoria)
    - KIOUPELIS, Parashos
    - MURPHY, Dominique
    - SOK, Edward (Family First Victoria)
  Ovens Valley District:
    - BUGGE, Mark (Freedom Party of Victoria)
    - FIDGE, Julian (Liberal Democrats)
    - KROMAR, Zoe (Australian Greens)
    - LESCHEN, Zuvele (Australian Labor Party - Victorian Branch)
    - McCURDY, Tim (The Nationals)
    - SLATER, Aisha (Animal Justice Party)
    - WISE, Anna (Family First Victoria)
  Pakenham District:
    - CLARKE, Sammi (Freedom Party of Victoria)
    - FARRELLY, David (Liberal)
    - GORE, Christopher (Family First Victoria)
    - MAIBAUM, Michelle (Australian Greens)
    - OWEN, Brett
    - PLEDGER-FIRTH, Hannah (Animal Justice Party)
    - SAGOO, Rajvir Singh
    - SARKESHIK, Sarasadat (Labour DLP)
    - SILADJI, Angela (Pauline Hanson's One Nation)
    - SMITH, Elissa (Legalise Cannabis Victoria)
    - VULIN, Emma (Australian Labor Party - Victorian Branch)
  Pascoe Vale District:
    - ADAMS, Elizabeth (Animal Justice Party)
    - BOLTON, Sue
    - CIANFLONE, Anthony (Australian Labor Party - Victorian Branch)
    - CIMBARO, Richard (Family First Victoria)
    - GLOVER, Margee (Fiona Patten's Reason Party)
    - HAH, Madaleine (Victorian Socialists)
    - PANOPOULOS, Angelica (Australian Greens)
    - WRIGHT, Tom (Liberal)
  Point Cook District:
    - ABDULOVSKI, Adrian (Freedom Party of Victoria)
    - BEECH, Terri (Animal Justice Party)
    - CHAUDHARY, Rakhi P. (New Democrats)
    - CRONKWRIGHT, Carolyn (Family First Victoria)
    - GARRA, Joe
    - GATTI, Lisa Jane (Transport Matters)
    - GRIMLEY, Scott (Derryn Hinch's Justice Party)
    - HAMMAN, Daniel (Labour DLP)
    - HILAKARI, Mathew (Australian Labor Party - Victorian Branch)
    - KHAN, Shamsher (Australian Greens)
    - LAW, Emma (Health Australia Party)
    - McAULAY, Alex (Victorian Socialists)
    - NEWHOUSE, Angela (Liberal)
    - SAWANT, Shwetali
    - ZHAO, Larry
  Polwarth District:
    - ATCHISON, Elisha (Animal Justice Party)
    - BORSOS, Denes C.
    - HUNTER, Hollie (Family First Victoria)
    - HUSSEIN, Hutch (Australian Labor Party - Victorian Branch)
    - McALLISTER, Hilary (Australian Greens)
    - REMENYI, Joseph Vincent (Derryn Hinch's Justice Party)
    - RIORDAN, Richard (Liberal)
  Prahran District:
    - CHAU, Wesa (Australian Labor Party - Victorian Branch)
    - EMILSEN, Ronald (Family First Victoria)
    - HIBBINS, Sam (Australian Greens)
    - LE HURAY, Alice (Animal Justice Party)
    - LUCAS, Matthew (Liberal)
    - MENADUE, Alan
  Preston District:
    - GRECO, Gaetano
    - LAHIFF-JENKINS, Carmen (Fiona Patten's Reason Party)
    - LAMBERT, Nathan (Australian Labor Party - Victorian Branch)
    - MATIAS, Angelique (Freedom Party of Victoria)
    - PALIOURAS, Amanda (Liberal)
    - PATERSON, Patchouli (Australian Greens)
    - PRICE, Steph (Victorian Socialists)
    - SANAGHAN, Brian
    - SOLIMAN, Raouf (Family First Victoria)
    - UNICOMB, Rachel (Animal Justice Party)
  Richmond District:
    - COWEN, Jeremy (Fiona Patten's Reason Party)
    - DE VIETRI, Gabrielle (Australian Greens)
    - FREIVERTS, Markus (Family First Victoria)
    - HO, Meca
    - MOON, Lucas (Liberal)
    - O'DWYER, Lauren (Australian Labor Party - Victorian Branch)
    - VIGGERS, Lis (Animal Justice Party)
    - WARD, Roz (Victorian Socialists)
  Ringwood District:
    - FOWLES, Will (Australian Labor Party - Victorian Branch)
    - GRIFFITH-JONES, Richard (Family First Victoria)
    - ROWE, Nick (Animal Justice Party)
    - RYAN, Gary (Labour DLP)
    - SIEMER, Robyn M. (Freedom Party of Victoria)
    - STEEN, Reuben (Australian Greens)
    - WATSON, Cynthia (Liberal)
  Ripon District:
    - GEORGE, Craig (Family First Victoria)
    - HAYLETT, Martha (Australian Labor Party - Victorian Branch)
    - JAMES, Earl (Australian Greens)
    - QUINCE, Bernard
    - RIGG, Wayne
    - SITTERS, Holly (Animal Justice Party)
    - SMITH, Luke (Shooters, Fishers & Farmers Vic)
    - STALEY, Louise (Liberal)
    - WILSON, Wren Louise (Derryn Hinch's Justice Party)
  Rowville District:
    - BURGESS, Stephen (Family First Victoria)
    - DI CAMILLO, Angelica (Australian Greens)
    - GLENANE, Diane (Animal Justice Party)
    - SEYMOUR, Nicole
    - SMULDERS, Peterine Elizabeth (Freedom Party of Victoria)
    - VERMA, Mannie Kaur (Australian Labor Party - Victorian Branch)
    - WELLS, Kim (Liberal)
  Sandringham District:
    - CAMPBELL, Rodney
    - CHALMERS, Jill (Family First Victoria)
    - EPPINGSTALL, Barbara (Animal Justice Party)
    - MARTIN, Clarke
    - PRESCOTT, Bettina (Australian Labor Party - Victorian Branch)
    - REGAN, Alysia (Australian Greens)
    - ROWSWELL, Brad (Liberal)
    - ZMEGAC, Karla (Labour DLP)
  Shepparton District:
    - CHRISTOE, Ian (Australian Greens)
    - COWAN, Liam (Australian Labor Party - Victorian Branch)
    - HAMMER, Cheryl (Liberal)
    - McGRATH, Sueie (Labour DLP)
    - O'KEEFFE, Kim (The Nationals)
    - SHEED, Suzanna
    - TAYLOR, Katherine (Animal Justice Party)
    - TEASDALE, Diane M. (Freedom Party of Victoria)
    - WHITE, Alison (Family First Victoria)
  South Barwon District:
    - ADAMS, Naomi (Animal Justice Party)
    - BARRON, Alan (Family First Victoria)
    - BATES, Leone (Labour DLP)
    - CHEESEMAN, Darren (Australian Labor Party - Victorian Branch)
    - DAWSON-SCOTT, Genevieve Frances (Australian Greens)
    - DEAN, Jeynelle Marie (Derryn Hinch's Justice Party)
    - KATOS, Andrew (Liberal)
    - TOMLINSON, Simone (Freedom Party of Victoria)
  South-West Coast District:
    - ALTMANN, Carol
    - ANDERSON, Jacinta (Animal Justice Party)
    - BRITNELL, Roma (Liberal)
    - BRUNT, Chris (Family First Victoria)
    - CAMPBELL, Thomas (Australian Greens)
    - DOUKAS, Jim
    - GASTON, Kylie (Australian Labor Party - Victorian Branch)
    - GRIMLEY, James Brash (Derryn Hinch's Justice Party)
    - McCLUSKEY, Michael
    - PURCELL, James
  St Albans District:
    - BENTLEY, Joel (Australian Greens)
    - CARACASSIS, Jason (Animal Justice Party)
    - CULLEN, Kim J. (Freedom Party of Victoria)
    - HOBART, Mark (Labour DLP)
    - KERR, Maria (Liberal)
    - MANNAN, Zaffer (New Democrats)
    - RUDD, Van Thanh (Victorian Socialists)
    - SULEYMAN, Natalie (Australian Labor Party - Victorian Branch)
    - TACHOS, Virginia
    - WALTON, Russell (Family First Victoria)
  Sunbury District:
    - BAYLISS, Peter (Labour DLP)
    - BULL, Josh (Australian Labor Party - Victorian Branch)
    - BURKE, Richard (Australian Greens)
    - COTTOM, Simmone (Liberal)
    - GALLAGHER, James (Victorian Socialists)
    - MOHR, Rohanna (Animal Justice Party)
    - PACE, Charles (Family First Victoria)
    - PATEL, Rushi Vijaykumar (New Democrats)
    - PINCINI, Laurence
  Sydenham District:
    - CHLIHI, Hajar (Victorian Socialists)
    - CULLIA, Joseph (Liberal)
    - HUTCHINS, Natalie (Australian Labor Party - Victorian Branch)
    - LEUNG, Karina (Animal Justice Party)
    - RADOVANI, Jakueline (Labour DLP)
    - RALPH, Maggie (Australian Greens)
    - RAMOS, Alejandro (Freedom Party of Victoria)
    - TAWADROS, Marvet (Family First Victoria)
  Tarneit District:
    - JEFFREY, Thomas (Family First Victoria)
    - MAQSOOD, Erum (Freedom Party of Victoria)
    - MILLER, Clare (Australian Greens)
    - MOINUDDIN, Aijaz
    - PATEL, Jaydeep (New Democrats)
    - RAHN, Maurita (Animal Justice Party)
    - SINGH, Preet (Liberal)
    - URIBE, Claudio (Victorian Socialists)
    - WIGHT, Dylan (Australian Labor Party - Victorian Branch)
  Thomastown District:
    - CVETKOVA, Kelly (Victorian Socialists)
    - HALFPENNY, Bronwyn (Australian Labor Party - Victorian Branch)
    - LEVENS, Evie (Animal Justice Party)
    - McNAMARA, Colleen (Family First Victoria)
    - SINAPI, Matt (Australian Greens)
    - SINGH, Gurdawar (Liberal)
  Warrandyte District:
    - JOSHI, Deepak (Australian Greens)
    - OAKLEY, Naomi (Australian Labor Party - Victorian Branch)
    - PILLI, Cynthia
    - RAE, Nicola (Animal Justice Party)
    - SMITH, Ryan (Liberal)
    - VERNAY, Richard (Family First Victoria)
  Wendouree District:
    - ADDISON, Juliana (Australian Labor Party - Victorian Branch)
    - BURNS, Ellen (Australian Greens)
    - COLBERT, Dianne (Labour DLP)
    - ECKEL, Bren
    - HARKNESS, Ian (Family First Victoria)
    - HILLS, Bryn (Animal Justice Party)
    - McINTOSH, Samantha (Liberal)
  Werribee District:
    - BARCATTA, Patrizia
    - BODDEKE, Jack (Australian Greens)
    - BREAKWELL, Kathryn (Labour DLP)
    - COLLINS, Trevor Russell (Transport Matters)
    - EMERSON, Matthew (Family First Victoria)
    - HOGAN, Karen (Health Australia Party)
    - HOPPER, Paul
    - KWAN, Heni Cazlynn
    - MUNRO, Sue (Victorian Socialists)
    - PALLAS, Tim (Australian Labor Party - Victorian Branch)
    - SEGRAVE, Josh (Animal Justice Party)
    - SHAW, Mia (Liberal)
    - STROTHER, Mark (Freedom Party of Victoria)
    - TANDON, Prashant (New Democrats)
    - WICKS, Patricia Anne (Derryn Hinch's Justice Party)
  Williamstown District:
    - ANSALONE, Alexander (Freedom Party of Victoria)
    - FISHER, Rochelle (Labour DLP)
    - HORNE, Melissa (Australian Labor Party - Victorian Branch)
    - KELLANDER, Daria (Liberal)
    - MACANDILI, Julien Q. (Victorian Socialists)
    - MACKEVICIUS, Patricia (Animal Justice Party)
    - MOSELY, Joshua (Family First Victoria)
    - RODOREDA, Suzette (Australian Greens)
  Yan Yean District:
    - BOUROUTZIS, Con (Freedom Party of Victoria)
    - GRIMLEY, Mandy Anne (Derryn Hinch's Justice Party)
    - HALL, James (Family First Victoria)
    - KATHAGE, Lauren (Australian Labor Party - Victorian Branch)
    - KRSTIC, Alexandar (Shooters, Fishers & Farmers Vic)
    - MASON, Samantha (Australian Greens)
    - PARRAMORE, Ruth (Animal Justice Party)
    - WELCH, Richard (Liberal)
    - WOOLDRIDGE, Jack (Labour DLP)
  Eastern Victoria Region, groups:
    - Angry Victorians Party
    - Animal Justice Party
    - Australian Greens
    - Australian Labor Party - Victorian Branch
    - Companions and Pets Party
    - Derryn Hinch's Justice Party
    - Family First Victoria
    - Fiona Patten's Reason Party
    - Freedom Party of Victoria
    - Health Australia Party
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal / The Nationals
    - Liberal Democrats
    - New Democrats
    - Pauline Hanson's One Nation
    - Sack Dan Andrews Restore Democracy
    - Shooters, Fishers & Farmers Vic
    - Sustainable Australia Party – Stop Overdevelopment / Corruption
    - Transport Matters
    - United Australia Party
    - Victorian Socialists
  Eastern Victoria Region, ungrouped candidates:
    - O'BRIEN, John
  North-Eastern Metropolitan Region, groups:
    - Angry Victorians Party
    - Animal Justice Party
    - Australian Greens
    - Australian Labor Party - Victorian Branch
    - Companions and Pets Party
    - Derryn Hinch's Justice Party
    - Family First Victoria
    - Fiona Patten's Reason Party
    - Freedom Party of Victoria
    - Health Australia Party
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal
    - Liberal Democrats
    - New Democrats
    - Pauline Hanson's One Nation
    - Sack Dan Andrews Restore Democracy
    - Shooters, Fishers & Farmers Vic
    - Sustainable Australia Party – Stop Overdevelopment / Corruption
    - Transport Matters
    - United Australia Party
    - Victorian Socialists
  Northern Metropolitan Region, groups:
    - Angry Victorians Party
    - Animal Justice Party
    - Australian Greens
    - Australian Labor Party - Victorian Branch
    - Companions and Pets Party
    - Derryn Hinch's Justice Party
    - Family First Victoria
    - Fiona Patten's Reason Party
    - Freedom Party of Victoria
    - Health Australia Party
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal
    - Liberal Democrats
    - New Democrats
    - Pauline Hanson's One Nation
    - Sack Dan Andrews Restore Democracy
    - Shooters, Fishers & Farmers Vic
    - Sustainable Australia Party – Stop Overdevelopment / Corruption
    - Transport Matters
    - United Australia Party
    - Victorian Socialists
  Northern Metropolitan Region, ungrouped candidates:
    - MANCELL, Colin John
  Northern Victoria Region, groups:
    - Angry Victorians Party
    - Animal Justice Party
    - Australian Greens
    - Australian Labor Party - Victorian Branch
    - Companions and Pets Party
    - Derryn Hinch's Justice Party
    - Family First Victoria
    - Fiona Patten's Reason Party
    - Freedom Party of Victoria
    - Health Australia Party
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal / The Nationals
    - Liberal Democrats
    - New Democrats
    - Pauline Hanson's One Nation
    - Sack Dan Andrews Restore Democracy
    - Shooters, Fishers & Farmers Vic
    - Sustainable Australia Party – Stop Overdevelopment / Corruption
    - Transport Matters
    - United Australia Party
    - Victorian Socialists
  South-Eastern Metropolitan Region, groups:
    - Angry Victorians Party
    - Animal Justice Party
    - Australian Greens
    - Australian Labor Party - Victorian Branch
    - Companions and Pets Party
    - Derryn Hinch's Justice Party
    - Family First Victoria
    - Fiona Patten's Reason Party
    - Freedom Party of Victoria
    - Health Australia Party
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal
    - Liberal Democrats
    - New Democrats
    - Pauline Hanson's One Nation
    - Sack Dan Andrews Restore Democracy
    - Shooters, Fishers & Farmers Vic
    - Sustainable Australia Party – Stop Overdevelopment / Corruption
    - Transport Matters
    - United Australia Party
    - Victorian Socialists
  South-Eastern Metropolitan Region, ungrouped candidates:
    - SAYED, Mehdi
  Southern Metropolitan Region, groups:
    - Angry Victorians Party
    - Animal Justice Party
    - Australian Greens
    - Australian Labor Party - Victorian Branch
    - Companions and Pets Party
    - Derryn Hinch's Justice Party
    - Family First Victoria
    - Fiona Patten's Reason Party
    - Freedom Party of Victoria
    - Health Australia Party
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal
    - Liberal Democrats
    - New Democrats
    - Pauline Hanson's One Nation
    - Sack Dan Andrews Restore Democracy
    - Shooters, Fishers & Farmers Vic
    - Sustainable Australia Party – Stop Overdevelopment / Corruption
    - Transport Matters
    - United Australia Party
    - Victorian Socialists
  Western Metropolitan Region, groups:
    - Angry Victorians Party
    - Animal Justice Party
    - Australian Greens
    - Australian Labor Party - Victorian Branch
    - Companions and Pets Party
    - Derryn Hinch's Justice Party
    - Family First Victoria
    - Fiona Patten's Reason Party
    - Freedom Party of Victoria
    - Health Australia Party
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal
    - Liberal Democrats
    - New Democrats
    - Pauline Hanson's One Nation
    - Sack Dan Andrews Restore Democracy
    - Shooters, Fishers & Farmers Vic
    - Sustainable Australia Party – Stop Overdevelopment / Corruption
    - Transport Matters
    - United Australia Party
    - Victorian Socialists
    - Unnamed group (ACKERMAN, Fred; BARROW, Mark)
    - Unnamed group (VILLAGONZALO, Walter; ALCORDO, Sam)
  Western Metropolitan Region, ungrouped candidates:
    - DEMIAN, Esther
  Western Victoria Region, groups:
    - Angry Victorians Party
    - Animal Justice Party
    - Australian Greens
    - Australian Labor Party - Victorian Branch
    - Companions and Pets Party
    - Derryn Hinch's Justice Party
    - Family First Victoria
    - Fiona Patten's Reason Party
    - Freedom Party of Victoria
    - Health Australia Party
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal / The Nationals
    - Liberal Democrats
    - New Democrats
    - Pauline Hanson's One Nation
    - Sack Dan Andrews Restore Democracy
    - Shooters, Fishers & Farmers Vic
    - Sustainable Australia Party – Stop Overdevelopment / Corruption
    - Transport Matters
    - United Australia Party
    - Victorian Socialists
  Western Victoria Region, ungrouped candidates:
    - HELLMUTH, Storm
```

## Appendix B. Full example: the 2026 state election

### B.1 About this example

This is a complete draw request for the 2026 Victorian state election, written in the style suggested in the [style guide](03-Style-guide.md). It has 101 draws: one for each of the 88 districts, a groups draw for each of the 8 regions, and an ungrouped candidates draw for the 5 regions that had ungrouped candidates. It was made from the candidate lists the VEC published.

- **Entries** are as the VEC published them, listed in alphabetical order.
- **Seven groups have no name.** Each is written as `Unnamed group`, with its candidates in brackets (style guide, section 4.2).
- **The seed sources are illustrative.** No verifiable draw was held in 2026. The times are 4 pm on Monday 9 November 2026, the afternoon the VEC held its ballot draws, after nominations closed at noon. [2] The Bitcoin block is the first one mined after that time.

### B.2 The draw request

```yaml
# Draw request for the 2026 Victorian state election.
# Example only: the seed sources are illustrative.
election: 2026 Victorian State Election
prepared_from: VEC candidate information spreadsheet, 9 November 2026; groups from each region's nominations page

seed:
  nist: 2026-11-09 16:00
  drand: 2026-11-09 16:00
  ethereum: 2026-11-09 16:00
  bitcoin: 975134

draws:
  Albert Park District:
    - BOLGER, Colleen (Victorian Socialists)
    - COOK, Andrew (Liberal Party of Australia - Victorian Division)
    - DRAGWIDGE, Georgie
    - KING, Adrian William
    - LINDRUM, Tam (One Nation Victoria)
    - SEMMENS, Sonya (Australian Greens Victoria)
    - TAYLOR, Nina (Australian Labor Party - Victorian Branch)
  Ashwood District:
    - FREGON, Matt (Australian Labor Party - Victorian Branch)
    - JOSHI, Hitendra K.
    - MITCHELL, Steven (One Nation Victoria)
    - RANDALL, Tim (Australian Greens Victoria)
    - UWIMANA, Enid (Family First Victoria)
    - VAN DER EYNDEN, Jacob (Victorian Socialists)
    - ZOGRAPHOS, Theo (Liberal Party of Australia - Victorian Division)
  Bass District:
    - BUCKINGHAM, Chris (Australian Labor Party - Victorian Branch)
    - CAUNEAC, Ben (Family First Victoria)
    - HALSTEAD, Rochelle (Liberal Party of Australia - Victorian Division)
    - JOBE, Chris (Victorian Socialists)
    - SCHELLEKENS, Nikole (One Nation Victoria)
    - THORN, Sophie (Australian Greens Victoria)
  Bayswater District:
    - BLEAKNEY, Kayte (One Nation Victoria)
    - BUXTON, Julie (Australian Labor Party - Victorian Branch)
    - CLARKE, Mathew
    - COOMBES, Gary (Family First Victoria)
    - FERGUSON, Alec (Victorian Socialists)
    - HUBBARD, Naomi (Democratic Labour Party (DLP))
    - KENNEDY, Jess (Australian Greens Victoria)
    - KITCHEN, David (Liberal Party of Australia - Victorian Division)
  Bellarine District:
    - KEOGH, Ronan (Victorian Socialists)
    - LOCKHART, Kate
    - MANUELL, Guy (Family First Victoria)
    - MARCHANT, Alison (Australian Labor Party - Victorian Branch)
    - MCRAE, Ross (One Nation Victoria)
    - POPE, Mitch (Australian Greens Victoria)
    - WHITEHEAD, Callum (Liberal Party of Australia - Victorian Division)
    - WILLIAMS, Dom (Socialist Alliance)
  Benambra District:
    - FUERY, Mike (Animal Justice Party)
    - MARTIN, Steve (Liberal Party of Australia - Victorian Division)
    - McKEEMAN, Lachie
    - PARTON, Graham (Australian Greens Victoria)
    - PEPPER, Evette (Family First Victoria)
    - QUILTY, Tim (Libertarian Party (formerly Liberal Democrats))
    - SHEPPARD, Kellie (One Nation Victoria)
    - VANGALEN, Alex (Victorian Socialists)
    - YOUNG, Oliver (Australian Labor Party - Victorian Branch)
  Bendigo East District:
    - DUNN, Bonnie (Animal Justice Party)
    - HAWKEN, Cheryl (One Nation Victoria)
    - HOSKINS, Kristie
    - JOHN, Des (Family First Victoria)
    - LETHLEAN, Andrew (National Party of Australia - Victoria)
    - NORSEN, Denali (Victorian Socialists)
    - RICKWOOD, Tim (Australian Labor Party - Victorian Branch)
    - TOLHURST, Michael (Australian Greens Victoria)
    - WRIGHT, Liz
  Bendigo West District:
    - BALDWIN, Brenton (Australian Labor Party - Victorian Branch)
    - HARISOPOULOS, Christos (Family First Victoria)
    - HUTCHINGS, David (National Party of Australia - Victoria)
    - MORGAN, Ellen (One Nation Victoria)
    - SHALEVSKI, Tayne (Victorian Socialists)
    - SHAW, Liza (Australian Greens Victoria)
    - TRANTER, Debra (Animal Justice Party)
  Bentleigh District:
    - KRUGER, Liam (Victorian Socialists)
    - LONSING, Herbert (One Nation Victoria)
    - PROCTOR, Claire (Australian Greens Victoria)
    - PUTT, Tynan (Liberal Party of Australia - Victorian Division)
    - STAIKOS, Nick (Australian Labor Party - Victorian Branch)
    - VAINORAS, Tony (Australian Citizens Party (Victorian Division))
  Berwick District:
    - AMARASIRI GUNAWARDANA, Nalinda (Victorian Socialists)
    - BATTIN, Brad (Liberal Party of Australia - Victorian Division)
    - DE PAOLIS, Vincenzo (Family First Victoria)
    - DE SILVA, Roshan (Australian Greens Victoria)
    - DOWLING, Scott (Australian Citizens Party (Victorian Division))
    - JOHN, David
    - KHAN, Rana (Australian Labor Party - Victorian Branch)
    - KING, Ethelyn (Libertarian Party (formerly Liberal Democrats))
    - PIASTRINO, Michael (One Nation Victoria)
  Box Hill District:
    - AFAJ, Saravina (Victorian Socialists)
    - BAKER, Jamie (One Nation Victoria)
    - CHEUNG, Heena
    - FAGG, Peter (Family First Victoria)
    - HAMER, Paul (Australian Labor Party - Victorian Branch)
    - HOUGUET, Sally (Liberal Party of Australia - Victorian Division)
    - McGRATH, Sue-Ellen (Democratic Labour Party (DLP))
    - QIN, Aaron (Australian Greens Victoria)
  Brighton District:
    - BAIN, Ebony (Australian Greens Victoria)
    - CASLEY, John
    - FAGAN, Alexander (One Nation Victoria)
    - HAIN, Anthony (Libertarian Party (formerly Liberal Democrats))
    - MULLAHY, Bridget (Australian Labor Party - Victorian Branch)
    - NEWBURY, James (Liberal Party of Australia - Victorian Division)
    - SMITH, Jessica (Victorian Socialists)
    - VINCENT, Barry (Family First Victoria)
  Broadmeadows District:
    - BOLTON, Sue (Socialist Alliance)
    - DUZOVA, Baris (Liberal Party of Australia - Victorian Division)
    - EL YOUSSEF, Mohamad
    - ELMUSTAPHA, Mohamad
    - KEIRS, Ethan (One Nation Victoria)
    - MATTHEWS-WARD, Kathleen (Australian Labor Party - Victorian Branch)
    - NASIM, Maryam (Australian Greens Victoria)
    - UNICOMB, Rachel (Animal Justice Party)
    - WILSON, Russell (Family First Victoria)
    - YOLBULAN, Mutullah Can (Victorian Socialists)
  Brunswick District:
    - AMANATIDIS, Jack
    - FARMER, Naomi (Victorian Socialists)
    - HELMAN, Adam (One Nation Victoria)
    - MARGELIS, John (Liberal Party of Australia - Victorian Division)
    - PULFORD, Adam (Australian Greens Victoria)
    - ROSE, India (Animal Justice Party)
    - STEGER, Gabe (Australian Labor Party - Victorian Branch)
    - YUAN, Melissa
  Bulleen District:
    - ATHARI, Mahdi (One Nation Victoria)
    - DALE, Tim (Australian Labor Party - Victorian Branch)
    - GUY, Matthew (Liberal Party of Australia - Victorian Division)
    - HARVEY, Bradley (Family First Victoria)
    - LIGHTBODY, Tomas (Australian Greens Victoria)
    - PALIOURAS, Amanda
    - RUBLEE, Greg
    - TAFIDIS, Dimitrios (Victorian Socialists)
  Bundoora District:
    - BROOKS, Colin (Australian Labor Party - Victorian Branch)
    - LAITALA, Nina (Australian Greens Victoria)
    - MURPHY-WEBSTER, Melissa
    - NICOLOSI, Chloe (Animal Justice Party)
    - PARR, Chris (Liberal Party of Australia - Victorian Division)
    - RANCIE, Rae (Family First Victoria)
    - SANYAL, Sagar (Victorian Socialists)
    - WHALLEY, Bruce (One Nation Victoria)
  Carrum District:
    - ABABNEH, Reema (Victorian Socialists)
    - KILKENNY, Sonya (Australian Labor Party - Victorian Branch)
    - MACKENZIE, Harley (Legalise Cannabis Victoria)
    - MATHEWS, Joshua (One Nation Victoria)
    - MOORE, Carolyn (Animal Justice Party)
    - PEGRUM, Zoe (Australian Greens Victoria)
    - SHELLEY, Jeff (Liberal Party of Australia - Victorian Division)
    - SMITH, Trevor (Libertarian Party (formerly Liberal Democrats))
  Caulfield District:
    - ABABNEH, Malak (Victorian Socialists)
    - ABELMAN, Michael (One Nation Victoria)
    - DOLEJŠÍ, Angel (Australian Greens Victoria)
    - GILBERT, Geneviève (Family First Victoria)
    - SHROOT, Yaakov Ziv
    - SOUTHWICK, David (Liberal Party of Australia - Victorian Division)
    - STAFRACE, Mikaela (Australian Labor Party - Victorian Branch)
  Clarinda District:
    - BAIN, Gavin (One Nation Victoria)
    - BOYD-EEDLE, Conor (Australian Greens Victoria)
    - MESSAGE, Kit (Victorian Socialists)
    - PAGANIS, John (Liberal Party of Australia - Victorian Division)
    - ROCHE, Liam (Libertarian Party (formerly Liberal Democrats))
    - TAK, Meng Heang (Australian Labor Party - Victorian Branch)
    - WHITE, Caroline
  Cranbourne District:
    - BAIRD, Craig (Libertarian Party (formerly Liberal Democrats))
    - FOREMAN, Shane (Family First Victoria)
    - HIRST, Andrew (One Nation Victoria)
    - MERCER, Annalise (Australian Greens Victoria)
    - RICHARDS, Pauline (Australian Labor Party - Victorian Branch)
    - TRIPODI, Gino (Liberal Party of Australia - Victorian Division)
    - URQUIOLA, Liam (Legalise Cannabis Victoria)
    - YUNIS, Reem (Victorian Socialists)
  Croydon District:
    - BRINDLEY, Glenn (One Nation Victoria)
    - FARR, Richard (Australian Labor Party - Victorian Branch)
    - FERNANDO, Lini (Australian Greens Victoria)
    - GRIMSHAW, Beth (Victorian Socialists)
    - SCHWAB, Nathan (Libertarian Party (formerly Liberal Democrats))
    - THOMAS, Nofoao (Family First Victoria)
    - VANDERWOLF, David
    - WOOLDRIDGE, Toby (Liberal Party of Australia - Victorian Division)
  Dandenong District:
    - BILLINGS, William (Liberal Party of Australia - Victorian Division)
    - D'ARCY, Catherine (Australian Greens Victoria)
    - FORTE, Jordan (Libertarian Party (formerly Liberal Democrats))
    - HARVEY, Jacqueline (Family First Victoria)
    - KHAN, Arshad Ali
    - McMAHON, Jack (Victorian Socialists)
    - WILLIAMS, Gabrielle (Australian Labor Party - Victorian Branch)
    - WRIGHT, Glenda (One Nation Victoria)
  Eildon District:
    - BARBER, Tim (One Nation Victoria)
    - BOND, Chloe (Animal Justice Party)
    - GIBSON, Kevin (Australian Labor Party - Victorian Branch)
    - GULPILIL, Talia (Australian Greens Victoria)
    - LITTLE, Dylan (Victorian Socialists)
    - MCLEISH, Cindy (Liberal Party of Australia - Victorian Division)
    - MOSELY, Joshua (Family First Victoria)
    - WARD, Tom
  Eltham District:
    - BROOKSBY, Louise (Animal Justice Party)
    - BUSBRIDGE, Rachel (Australian Greens Victoria)
    - BYRNES, Paul (Liberal Party of Australia - Victorian Division)
    - MARASEA, Steven (Libertarian Party (formerly Liberal Democrats))
    - RICHES, Maeve (Victorian Socialists)
    - WARD, Vicki (Australian Labor Party - Victorian Branch)
    - WEATHERLEY, Jessie (One Nation Victoria)
  Essendon District:
    - ADAMS, Ava
    - BARNES, John (One Nation Victoria)
    - KEDEM, Michal (Victorian Socialists)
    - LE DEUX, Tommy (Liberal Party of Australia - Victorian Division)
    - MOHAMUD, Anab
    - THEODOSIS, Kat (Australian Labor Party - Victorian Branch)
    - WILLIAMS, James (Australian Greens Victoria)
    - YILDIZ, Oscar
  Eureka District:
    - BALLINGER, Paul (One Nation Victoria)
    - HARKNESS, Ian Maxwell (Family First Victoria)
    - McCOLL, Sam (Australian Greens Victoria)
    - MORRISON, Wendy (Animal Justice Party)
    - MUIR, Emma (Liberal Party of Australia - Victorian Division)
    - RAVEN, Andy (Victorian Socialists)
    - SETTLE, Michaela (Australian Labor Party - Victorian Branch)
    - VENDITTI-TAYLOR, Steven
    - ZIVKOVIC, Belinda
  Euroa District:
    - CAMPBELL, Steve (One Nation Victoria)
    - CLEELAND, Annabelle (National Party of Australia - Victoria)
    - KELLY, Julian (Australian Labor Party - Victorian Branch)
    - KELLY, Karina (Animal Justice Party)
    - LYLE, Zoe (Victorian Socialists)
    - REGAN, Alysia (Australian Greens Victoria)
    - TAOUK, Moussa (Family First Victoria)
  Evelyn District:
    - HEALD, Jan (Animal Justice Party)
    - HENLEY, Andrew (Australian Greens Victoria)
    - KILLEY, Daniel (One Nation Victoria)
    - O'BRIEN, Michelle (Family First Victoria)
    - SCANLON, James (Victorian Socialists)
    - SHERLOCK, Analise (Australian Labor Party - Victorian Branch)
    - VALLENCE, Bridget (Liberal Party of Australia - Victorian Division)
  Footscray District:
    - CALDER, Daryle (Climate Action Now)
    - CHANG, Tim (Liberal Party of Australia - Victorian Division)
    - CUMMING, Catherine
    - DINH, Hai
    - DUFF, Jasmine (Victorian Socialists)
    - FELATE, Andualem (The Republican Make Australia Great Again)
    - FLORES, Ana (Family First Victoria)
    - HALL, Katie (Australian Labor Party - Victorian Branch)
    - HESS, Kristina (I'm Voting to Avoid the Fine)
    - IBRAHIM, Marcus
    - LEWIS, Daniel (Free Palestine)
    - LOPEZ, Alexander (One Nation Victoria)
    - MARSH, Jess
    - NGUYEN, Minh Quan (The West Party)
    - PEREYRA, Elena (Australian Greens Victoria)
  Frankston District:
    - ABRAHAM, Chrysten
    - AMBRY, Bree (Liberal Party of Australia - Victorian Division)
    - BARRY, Nicola
    - CHEESEMAN, Andrew (Victorian Socialists)
    - EDBROOKE, Paul (Australian Labor Party - Victorian Branch)
    - GOULAS, Katie (Australian Greens Victoria)
    - HARMAN, Julie (Animal Justice Party)
    - KELSALL, Henry
    - KNIPE, Jeff (Legalise Cannabis Victoria)
    - NICHOLES, Peter (Family First Victoria)
    - STAFFORD, Paul (One Nation Victoria)
  Geelong District:
    - BENGTSSON, Maria (Family First Victoria)
    - COUZENS, Christine (Australian Labor Party - Victorian Branch)
    - DE LORENZO, John (One Nation Victoria)
    - FLYNN, Emilie (Australian Greens Victoria)
    - GRULL, Brenden (Socialist Alliance)
    - MACPHERSON, Pippa (Animal Justice Party)
    - POBJOY, Andy (Liberal Party of Australia - Victorian Division)
    - VANDERPOL, Bree (Victorian Socialists)
  Gippsland East District:
    - ESPESETH, Amy (Victorian Socialists)
    - GOODMAN, Steve (One Nation Victoria)
    - MUIR, Ricky (Shooters, Fishers and Farmers Party Victoria)
    - MUNRO, Ash (Australian Greens Victoria)
    - RENDELL, Gemma (National Party of Australia - Victoria)
    - STEPHENS, Sonny (Australian Labor Party - Victorian Branch)
    - WATERS, Alison (Family First Victoria)
  Gippsland South District:
    - BARRY-MACAULAY, Amy (Australian Labor Party - Victorian Branch)
    - EVANS, Zave (Australian Greens Victoria)
    - McAULIFFE, Jessica (Animal Justice Party)
    - McGENNISKEN, Lachie (Victorian Socialists)
    - O'BRIEN, Danny (National Party of Australia - Victoria)
    - SCHUHMANN, Phillip
    - WILKIE, Bianca (One Nation Victoria)
  Glen Waverley District:
    - COX, Brad (One Nation Victoria)
    - DOBIE, Anna (Family First Victoria)
    - MULLAHY, John (Australian Labor Party - Victorian Branch)
    - NADARAJAH, Segar (Democratic Labour Party (DLP))
    - SIOW, Nicholas (Victorian Socialists)
    - SUN, Jacky (Liberal Party of Australia - Victorian Division)
    - WHITE, Toyo (Australian Greens Victoria)
  Greenvale District:
    - FURINA, Rosanna (Animal Justice Party)
    - MCGINNESS, Declan (Australian Greens Victoria)
    - MOORE, Chris (One Nation Victoria)
    - OVEREND, Jim (Liberal Party of Australia - Victorian Division)
    - SAID, Hassan
    - SMELOV, Kirill (Victorian Socialists)
    - TITHERIDGE, Michael (Family First Victoria)
    - WALTERS, Iwan (Australian Labor Party - Victorian Branch)
    - YOHANNA, Mazen (Australian Citizens Party (Victorian Division))
    - ZOUGHAIB, Yehya
  Hastings District:
    - ANGELICO, Peter (One Nation Victoria)
    - COULSON, Chloe (Animal Justice Party)
    - DENMAN, Michael (Victorian Socialists)
    - MERCURIO, Paul (Australian Labor Party - Victorian Branch)
    - SCHIEFLER, Frank (Liberal Party of Australia - Victorian Division)
    - SMART, Jason
    - WILLOUGHBY, Isaac (Australian Greens Victoria)
  Hawthorn District:
    - CROSBY, Clive (Australian Labor Party - Victorian Branch)
    - IBUKI, Shima
    - McENEARNEY, Tess (Victorian Socialists)
    - NICOLL, Adam (Family First Victoria)
    - PESUTTO, John (Liberal Party of Australia - Victorian Division)
    - PRIBILOVICS, Paul (One Nation Victoria)
    - ROCHA, Kylie (Australian Greens Victoria)
  Ivanhoe District:
    - BERGMAN, Dora
    - CARBINES, Anthony (Australian Labor Party - Victorian Branch)
    - CASONATO, Ren (Family First Victoria)
    - CRAWLEY, Nina (Australian Greens Victoria)
    - HUTCHINSON, Wayne (One Nation Victoria)
    - KENNEDY, Michelle
    - LOPEZ RIOS, Oscar (Liberal Party of Australia - Victorian Division)
    - MILNE, Ben (Victorian Socialists)
  Kalkallo District:
    - DADISHO, Eddie (Liberal Party of Australia - Victorian Division)
    - DOBSON, Jeanette (Family First Victoria)
    - ISLAM, Rebeca
    - LYNCH, Matthew (Animal Justice Party)
    - MILLETT, Courtney (Victorian Socialists)
    - SPENCE, Ros (Australian Labor Party - Victorian Branch)
    - STEANS, Troy (One Nation Victoria)
    - TIWARI, Payal (Australian Greens Victoria)
  Kew District:
    - CARTER, Jackie (Australian Greens Victoria)
    - DAVIS, Finlay
    - HALES, Juliet (Animal Justice Party)
    - LAIRD, David (One Nation Victoria)
    - LIANG, Man
    - LINCOLNE, Samantha (Victorian Socialists)
    - SEELEY, Ann (Family First Victoria)
    - SUN, David (Australian Labor Party - Victorian Branch)
    - TORNEY, Sophie
    - WILSON, Jess (Liberal Party of Australia - Victorian Division)
  Kororoit District:
    - CHAKOMA, Jack (Liberal Party of Australia - Victorian Division)
    - GRIGOROVITCH, Luba (Australian Labor Party - Victorian Branch)
    - HASSAN, Rayan (Victorian Socialists)
    - KANDPAL, Vasundhara (Animal Justice Party)
    - MCDONALD, Joyce (Australian Greens Victoria)
    - MELNIKOV, Seva (One Nation Victoria)
    - PATTERSON, Nick (Family First Victoria)
    - PIDI, Divya (The Republican Make Australia Great Again)
    - SOUTHERN, Donna (The West Party)
  Lara District:
    - BEDDOE, Tim (Liberal Party of Australia - Victorian Division)
    - GEORGE, Ella (Australian Labor Party - Victorian Branch)
    - HATHWAY, Sarah (Socialist Alliance)
    - LONG, Samantha (Animal Justice Party)
    - RANDALL, Oliver (Victorian Socialists)
    - SLATER, Theresa (Australian Greens Victoria)
    - SPYROS, Steven (One Nation Victoria)
    - UWIZEYIMANA, Tina (Family First Victoria)
  Laverton District:
    - CHITTEDI, Suchithra (The Republican Make Australia Great Again)
    - CONNOLLY, Sarah (Australian Labor Party - Victorian Branch)
    - GARCIA, Jo (Family First Victoria)
    - MANSOURI JAJAEE, Shohre (Animal Justice Party)
    - MENDELSOHN, Emma (The West Party)
    - NGUYEN, Lucy (Australian Greens Victoria)
    - NOUNE, Ghada (Liberal Party of Australia - Victorian Division)
    - PAREDES, Rufo (One Nation Victoria)
    - RUDD, Van Thanh (Victorian Socialists)
  Lowan District:
    - BUTLER, Kieran
    - DOWNEY, Jos (Victorian Socialists)
    - ELMES, Lee-Ann (Family First Victoria)
    - HYSLOP, Karen (Australian Democrats)
    - KEALY, Emma (National Party of Australia - Victoria)
    - MORAN, Jeff (Australian Greens Victoria)
    - PARTRIDGE, Andrew (One Nation Victoria)
    - PAVLOVICH, Sue (Australian Labor Party - Victorian Branch)
  Macedon District:
    - BONANNO, Dom
    - DEATH, Annette (Australian Labor Party - Victorian Branch)
    - KENDALL, Kate (Liberal Party of Australia - Victorian Division)
    - KORINFSKY, Natalie (Animal Justice Party)
    - MAYNE, Bernadette (Family First Victoria)
    - MCRAE MCLEOD, Marley (Australian Greens Victoria)
    - PAROLIN, Damien (One Nation Victoria)
    - SETON, Michael
    - WILSON, Catherine (Victorian Socialists)
  Malvern District:
    - BODE, Edward (One Nation Victoria)
    - HAMER, Amelia (Liberal Party of Australia - Victorian Division)
    - KATSIKIS, Georgia (Australian Greens Victoria)
    - LEONARD, Gavin (Victorian Socialists)
    - MARTIN, Peter (Australian Labor Party - Victorian Branch)
    - SEGAL, David (Libertarian Party (formerly Liberal Democrats))
    - ZIGOURAS, Christina
  Melbourne District:
    - CAMILLO, Rafael (Liberal Party of Australia - Victorian Division)
    - COURTIS, Phillip (One Nation Victoria)
    - GRIFFITHS, Davydd (Australian Labor Party - Victorian Branch)
    - JONES, Naomi (Animal Justice Party)
    - MCCATHIE, Rob (Libertarian Party (formerly Liberal Democrats))
    - SANDELL, Ellen (Australian Greens Victoria)
    - TUCKFIELD, Rowan
    - VAN DEN LAMB, Jordan (Victorian Socialists)
    - YUSUF, Mohamed
  Melton District:
    - ADIN-JAMES, Fiona (Animal Justice Party)
    - BINGHAM, Jarrod (Liberal Party of Australia - Victorian Division)
    - BORG, Broden (Australian Labor Party - Victorian Branch)
    - FARUQ, M.D. Omor
    - FRASER, Jason
    - KATSELIS, Matthew (One Nation Victoria)
    - KELLY, Daire (Victorian Socialists)
    - LEGRO, Hayden (The West Party)
    - LEVCHENKOVA, Veronika (Australian Greens Victoria)
    - PERERA, Jason Spencer
    - WEST, Marlene (Family First Victoria)
  Mildura District:
    - BENHAM, Jade (National Party of Australia - Victoria)
    - CLEMENTS, Katie (Australian Greens Victoria)
    - COOPER, Guy (One Nation Victoria)
    - FRIES, Vanessa (Animal Justice Party)
    - NAYEF, Renee (Victorian Socialists)
    - NTAHOMVUKIYE, Joselyne (Family First Victoria)
    - ZIGOURAS, Stella (Australian Labor Party - Victorian Branch)
  Mill Park District:
    - DRYSDALE, Joel (Liberal Party of Australia - Victorian Division)
    - LAMBOURN, Jesse (Victorian Socialists)
    - LEVENS, Eve (Animal Justice Party)
    - McLINDON, Aidan
    - NEALY, Elizabeth (Australian Labor Party - Victorian Branch)
    - TSOUTSOULIS, Arthur (One Nation Victoria)
    - VAN DER END, Kath (Family First Victoria)
    - ZACHARIAS, Binoy (Australian Greens Victoria)
  Monbulk District:
    - BLAIR, Merran (Australian Greens Victoria)
    - BRIGGS, Noah (Victorian Socialists)
    - DE MARTINO, Daniela (Australian Labor Party - Victorian Branch)
    - DOWELL, Adrian (One Nation Victoria)
    - FITZMAURICE, Clare (Liberal Party of Australia - Victorian Division)
    - MANNERS, Craig (Family First Victoria)
    - WORMALD, Alyssa (Animal Justice Party)
  Mordialloc District:
    - BRESKIN, Alex (Australian Greens Victoria)
    - HOSSAIN, Mahee (Victorian Socialists)
    - O'HALLORAN, Paul (Liberal Party of Australia - Victorian Division)
    - POTUCEK, Lily (Family First Victoria)
    - RICHARDSON, Tim (Australian Labor Party - Victorian Branch)
    - THOMPSON, Renee (Legalise Cannabis Victoria)
    - TICEHURST, Nadia (One Nation Victoria)
    - VERSTEEGEN, Rachel (Libertarian Party (formerly Liberal Democrats))
  Mornington District:
    - BEARDS, Ashli (One Nation Victoria)
    - BROWNLIE, Gene (Victorian Socialists)
    - CREWTHER, Chris (Liberal Party of Australia - Victorian Division)
    - GOFFIN, Melissa
    - MACDONALD, Kerry (Australian Labor Party - Victorian Branch)
    - MAHER, Adrian
    - TITCHER, Kai (Australian Greens Victoria)
  Morwell District:
    - ACREMAN, Natalie (Victorian Socialists)
    - CAMERON, Martin (National Party of Australia - Victoria)
    - CLARKE, Brendan (Family First Victoria)
    - HINE, Rochelle (Australian Greens Victoria)
    - LUND, Tracie (Australian Labor Party - Victorian Branch)
    - McPHEE, Ross (Democratic Labour Party (DLP))
    - MURPHY, Casey (One Nation Victoria)
  Mulgrave District:
    - BUCHANAN, Connor (Victorian Socialists)
    - COOK, Ian
    - DOBRZYNSKI, Stewart (Family First Victoria)
    - FOSTER, Eden (Australian Labor Party - Victorian Branch)
    - REBBECHI, Cody (One Nation Victoria)
    - SCHOFIELD, Paul J (Australian Greens Victoria)
    - THEODOSSOPOULOU, Fotini (Libertarian Party (formerly Liberal Democrats))
    - TRAN, Charles (Liberal Party of Australia - Victorian Division)
  Murray Plains District:
    - COLLARD, Peita (Animal Justice Party)
    - COOK, Zoe (Australian Greens Victoria)
    - GRUNDY, Christine (Australian Labor Party - Victorian Branch)
    - HOSKING, Brett (National Party of Australia - Victoria)
    - MCDONALD, Ewan (Family First Victoria)
    - SANIF, Asyiqin (Victorian Socialists)
    - SMITH, Garner (One Nation Victoria)
  Narracan District:
    - DETHLEFS, Geoff (Family First Victoria)
    - FARNHAM, Wayne (Liberal Party of Australia - Victorian Division)
    - LANGLEY, Jannette (Australian Labor Party - Victorian Branch)
    - LUCAS, Ben (One Nation Victoria)
    - PAGE, Moss (Victorian Socialists)
    - WEAVER, Alyssa (Australian Greens Victoria)
  Narre Warren North District:
    - CRUTCHFIELD, Sebastian (One Nation Victoria)
    - EMMANUEL, Cristina (Family First Victoria)
    - LEAHY, Martin (Legalise Cannabis Victoria)
    - McCRACKEN, Lachlan (Victorian Socialists)
    - NATHANIELSZ, Shemane (Liberal Party of Australia - Victorian Division)
    - PERRY, Hayley (Australian Greens Victoria)
    - UTOYO, Joshua (Libertarian Party (formerly Liberal Democrats))
    - WILSON, Belinda (Australian Labor Party - Victorian Branch)
  Narre Warren South District:
    - CURRIE, Alan (Family First Victoria)
    - DENKER, Lydia (Libertarian Party (formerly Liberal Democrats))
    - HAMMOND, Trevor (One Nation Victoria)
    - KOOMEN, Stefan (Australian Labor Party - Victorian Branch)
    - McCRACKEN, Bailey (Victorian Socialists)
    - NAMBU, Jill (Australian Greens Victoria)
    - PETERSON, Norliah (Liberal Party of Australia - Victorian Division)
    - WATSON, Scott
  Nepean District:
    - BROWN, Mike (Family First Victoria)
    - CHAMPION, Tamara (Animal Justice Party)
    - HEALY, Sianan (Australian Greens Victoria)
    - HERCUS, Darren (One Nation Victoria)
    - MARSH, Anthony (Liberal Party of Australia - Victorian Division)
    - ROBBINS, Kim
    - SNOWBALL, Surbhi (Australian Labor Party - Victorian Branch)
    - TOSCANO, Joseph
    - WILLCOCKS, Seth (Victorian Socialists)
  Niddrie District:
    - BYRNE, Samantha (Liberal Party of Australia - Victorian Division)
    - CARROLL, Ben (Australian Labor Party - Victorian Branch)
    - CHITTEDI, Karthik Reddy (The Republican Make Australia Great Again)
    - HASELGROVE, Salomae (Animal Justice Party)
    - LAWS, Brendan (Victorian Socialists)
    - METE, Domenic (Democratic Labour Party (DLP))
    - NGUYEN, Lana (Australian Greens Victoria)
    - PATRIKEOS, Brett (The West Party)
    - SFAMENI, Sam
    - TAVERNA, Jason (One Nation Victoria)
    - THEODOROU, George (Family First Victoria)
  Northcote District:
    - AWAD, Lynda (Liberal Party of Australia - Victorian Division)
    - BRADBURY, Christopher (One Nation Victoria)
    - CIMBARO, Richard (Family First Victoria)
    - GOME, Campbell (Australian Greens Victoria)
    - HILLMAN, Ian
    - KAFEL, Hannah (Free Palestine)
    - LARKIN, Kath (Victorian Socialists)
    - PENMAN, Jim (Libertarian Party (formerly Liberal Democrats))
    - PILLEY, Clive (I'm Voting to Avoid the Fine)
    - THEOPHANOUS, Kat (Australian Labor Party - Victorian Branch)
  Oakleigh District:
    - BUGTER, Rowdy (Victorian Socialists)
    - CARTER, Brooke (One Nation Victoria)
    - DIMOPOULOS, Steve (Australian Labor Party - Victorian Branch)
    - GRINTER, Matthew (Family First Victoria)
    - HSIEH, Hsiang-Han (Australian Greens Victoria)
    - JUNG, Martin (Liberal Party of Australia - Victorian Division)
  Ovens Valley District:
    - FIDGE, Julian (Libertarian Party (formerly Liberal Democrats))
    - GILBERT, Benjamin (Australian Greens Victoria)
    - LITCHFIELD, Sue (Animal Justice Party)
    - MANNING, Steve
    - McCURDY, Tim (National Party of Australia - Victoria)
    - MURPHY, Bronwyn (Victorian Socialists)
    - NORTON-SMITH, Carol (Family First Victoria)
    - ROUEL, James (One Nation Victoria)
    - SMITH, Jennifer (Australian Labor Party - Victorian Branch)
  Pakenham District:
    - DAVIES, Stephanie
    - DYSON, Radmila (Liberal Party of Australia - Victorian Division)
    - FRENCH, Raymond
    - GRIGG, Stephanie (Victorian Socialists)
    - HAMALAINEN, Jesse (Democratic Labour Party (DLP))
    - HANDS, Kate (Libertarian Party (formerly Liberal Democrats))
    - OGDEN, Lucas
    - PICKERING, Warren (One Nation Victoria)
    - SOLIVEN, Alessandra (Australian Labor Party - Victorian Branch)
    - YAWARI, Nasser (Australian Greens Victoria)
  Pascoe Vale District:
    - ANDREWARTHA, Jacob (Socialist Alliance)
    - ASHTON, Kathrine (Family First Victoria)
    - CIANFLONE, Anthony (Australian Labor Party - Victorian Branch)
    - GANCI, Rosemarie Pauline (One Nation Victoria)
    - HAUPT, Kerry (I'm Voting to Avoid the Fine)
    - HICKEY, Amanda (Free Palestine)
    - LAWRENCE, Stuart (Climate Action Now)
    - PANOPOULOS, Angelica (Australian Greens Victoria)
    - SHAMSILI, Yasemin (Victorian Socialists)
    - TAGGAR, Rohit (Liberal Party of Australia - Victorian Division)
  Point Cook District:
    - ALLE, Kirti (The Republican Make Australia Great Again)
    - GRECH, Mark (The West Party)
    - HILAKARI, Mathew (Australian Labor Party - Victorian Branch)
    - KELLY, Paul (Democratic Labour Party (DLP))
    - KRISHNA PANDI, Ponraj (Australian Greens Victoria)
    - LAINE, Taylor (Victorian Socialists)
    - MEURE, Keith (Family First Victoria)
    - REDDY, Raja (Liberal Party of Australia - Victorian Division)
    - REID, Cameron (One Nation Victoria)
  Polwarth District:
    - CARBINS, Brenton (Australian Citizens Party (Victorian Division))
    - COLLA, Vince (Family First Victoria)
    - HOLDEN, Jesse (Australian Greens Victoria)
    - HUSSEIN, Hutch (Australian Labor Party - Victorian Branch)
    - MALCOLM, Anna (One Nation Victoria)
    - RIORDAN, Richard (Liberal Party of Australia - Victorian Division)
    - TOLLEY, Lula (Victorian Socialists)
  Prahran District:
    - DI CAMILLO, Angelica (Australian Greens Victoria)
    - DICKS, Max
    - DOUEIHI, Clayton (Victorian Socialists)
    - FINNIGAN, Tosh-Jake
    - HOPPER, Meghan (Australian Labor Party - Victorian Branch)
    - JONAS, Morgan (Safety Victoria – Violent Crime Prevention)
    - JONES, Daniel (Free Palestine)
    - LEETON WATTS, George
    - MENADUE, Alan
    - O'NEILL, G. Daniel (Animal Justice Party)
    - VIRSU, Shaun (One Nation Victoria)
    - WESTAWAY, Rachel (Liberal Party of Australia - Victorian Division)
    - WONG, Nicholas (Climate Action Now)
  Preston District:
    - AL KATRANJI, Hamza (Liberal Party of Australia - Victorian Division)
    - ASHMORE, Serena (Victorian Socialists)
    - BRYANT, Mark (Free Palestine)
    - CHIN, Zheng
    - DATE, Tim (I'm Voting to Avoid the Fine)
    - DOWER, Simon (Climate Action Now)
    - FOWLES, William
    - GUARDIANI, Franco (One Nation Victoria)
    - LAMBERT, Nathan (Australian Labor Party - Victorian Branch)
    - SANGARYA, Loki (Australian Greens Victoria)
    - VALENCIA, Julio (Family First Victoria)
  Richmond District:
    - APONSO, Charles (Liberal Party of Australia - Victorian Division)
    - de VIETRI, Gabrielle (Australian Greens Victoria)
    - DITE, Chris (Victorian Socialists)
    - GRAY, Bernadette (Libertarian Party (formerly Liberal Democrats))
    - MAYNARD, Christine
    - MCKENZIE, Sarah (Australian Labor Party - Victorian Branch)
    - MEYER, David
    - PEAD-PHILIPSON, Jack (Australian Democrats)
    - RINDFLEISH, Harrison (One Nation Victoria)
  Ringwood District:
    - CUTTS, Prue
    - GARDNER, Jack (Victorian Socialists)
    - HALSE, Rachel (Australian Labor Party - Victorian Branch)
    - HUANG, Elaine (Family First Victoria)
    - McGOWAN, Nick (Liberal Party of Australia - Victorian Division)
    - MILLS, Amy (Australian Greens Victoria)
    - NORTON, Christopher William (Democratic Labour Party (DLP))
    - O'CONNOR, John (One Nation Victoria)
    - WALKER, Lyndon (Animal Justice Party)
  Ripon District:
    - ANDREI, Trevor Scott
    - ARMSTRONG, Jo (National Party of Australia - Victoria)
    - BARRY, Jeff (Libertarian Party (formerly Liberal Democrats))
    - BRENNAN-JONES, Taylah (Victorian Socialists)
    - BUXTON, Donna (One Nation Victoria)
    - DRYLIE, Tim (Australian Greens Victoria)
    - HAYLETT, Martha (Australian Labor Party - Victorian Branch)
    - MCGRATH, Mark (Family First Victoria)
    - QUINCE, Bernard
    - READ, Megan (Liberal Party of Australia - Victorian Division)
    - SKRUZNY, Ronald (Democratic Labour Party (DLP))
    - WOJTKOWSKI, Krzysztof (Shooters, Fishers and Farmers Party Victoria)
  Rowville District:
    - DOBRZYNSKI, Fiona (Family First Victoria)
    - HIEMSTRA, Lars (Victorian Socialists)
    - MASSEY, David (Australian Greens Victoria)
    - ROBSON, Scott (Libertarian Party (formerly Liberal Democrats))
    - SHAHBAZ, Muhammad (Australian Labor Party - Victorian Branch)
    - WATT, Bradley (One Nation Victoria)
    - WILLIAMS, Max (Liberal Party of Australia - Victorian Division)
  Sandringham District:
    - BLIGHT, Anthony (One Nation Victoria)
    - FOTAKIS, Timon (Australian Greens Victoria)
    - ROWSWELL, Brad (Liberal Party of Australia - Victorian Division)
    - SAGRIS-DESMOND, Anastasia (Australian Labor Party - Victorian Branch)
    - STEVENSON, Lauren (Victorian Socialists)
  Shepparton District:
    - BRYANT, Phillip (One Nation Victoria)
    - COSTA, Lou
    - FIN, Cayla (Australian Labor Party - Victorian Branch)
    - HOCKING, Karen (Victorian Socialists)
    - MURPHY-GINGER, Faith (Animal Justice Party)
    - SALI, Shane (National Party of Australia - Victoria)
    - VARKEY, Johnson
    - VERNEY, Grace (Australian Greens Victoria)
    - WHITE, Alison (Family First Victoria)
  South Barwon District:
    - BARRON, Alan (Family First Victoria)
    - GEARD, Josh (One Nation Victoria)
    - GORMAN, Madilyn (Victorian Socialists)
    - HEDLEY, Freya (Socialist Alliance)
    - NELSON, Ron
    - PETTIT, Libby (Liberal Party of Australia - Victorian Division)
    - SCHERRER, Izzy (Australian Greens Victoria)
    - THISTLETON, Rebecca (Australian Labor Party - Victorian Branch)
  South-West Coast District:
    - BRITNELL, Roma (Liberal Party of Australia - Victorian Division)
    - BUCHAN, Tamhas (Family First Victoria)
    - GOVANSTONE, Andrew (Australian Labor Party - Victorian Branch)
    - HUGHES, Richard (One Nation Victoria)
    - SHEPPARD, Hera (Victorian Socialists)
    - WATTS, Silver Rose (Australian Greens Victoria)
  St Albans District:
    - COWELL, John (One Nation Victoria)
    - DAVINDER KAUR (The Republican Make Australia Great Again)
    - DUNSTAN, Rob (Liberal Party of Australia - Victorian Division)
    - HAKIZIMANA, Alex (Family First Victoria)
    - HUYNH, Thuc Bao (Australian Greens Victoria)
    - JANTEN, Kerry
    - NGUYEN, Leanna (Victorian Socialists)
    - SULEYMAN, Natalie (Australian Labor Party - Victorian Branch)
    - WALKER, Luân (The West Party)
  Sunbury District:
    - BATRES, Elmer (Family First Victoria)
    - BETHI, Bhasker Reddy (The Republican Make Australia Great Again)
    - BREMNER, Adam (Victorian Socialists)
    - BULL, Josh (Australian Labor Party - Victorian Branch)
    - COTTOM, Simmone (Liberal Party of Australia - Victorian Division)
    - DABROWSKI, Elita (One Nation Victoria)
    - GRANGER-BROWN, Lauren (Australian Greens Victoria)
    - MEDCRAFT, Steve Jack
    - MOHR, Rohanna (Animal Justice Party)
    - STAFFORD, John (Democratic Labour Party (DLP))
    - VINE, Geoff (The West Party)
  Sydenham District:
    - BAUCH, Joh (One Nation Victoria)
    - CROES, Nancy G (Family First Victoria)
    - JANE, Maggie (Australian Greens Victoria)
    - KERR, Maria
    - KHAN, Shania (Victorian Socialists)
    - LANCASHIRE, Bruce (The West Party)
    - LANKALA KENDERLA, Laxmi (The Republican Make Australia Great Again)
    - MOUSSI, Nathalie (Liberal Party of Australia - Victorian Division)
    - POON, Bruce (Animal Justice Party)
    - RASIC, Uros (Australian Labor Party - Victorian Branch)
    - SINCLAIR, Brandon (Democratic Labour Party (DLP))
    - VANDENBERG, Ashleigh
  Tarneit District:
    - AHMED, Rahima Ibrahim
    - ELSBURY, Andrew (The West Party)
    - ISLAM, SM Zaberul
    - MOINUDDIN, Aijaz
    - NIYONGABIRE, Horizana (Family First Victoria)
    - RAHN, Maurita (Animal Justice Party)
    - RIFAI, A. Raheem (Australian Greens Victoria)
    - SUDHAGANI, Sindhu (The Republican Make Australia Great Again)
    - UPPARLAPALLE, Venkat Ram (Liberal Party of Australia - Victorian Division)
    - VAN KEULEN, Leah (Victorian Socialists)
    - VILLAGONZALO, Walter (One Nation Victoria)
    - WIGHT, Dylan (Australian Labor Party - Victorian Branch)
  Thomastown District:
    - ANTHONY, Nadia (One Nation Victoria)
    - HALFPENNY, Bronwyn (Australian Labor Party - Victorian Branch)
    - RANCIE, Rob (Family First Victoria)
    - REDDY, Priya (Victorian Socialists)
    - STOJCEVSKI, Belinda (Liberal Party of Australia - Victorian Division)
    - TREWELLA, Gavin (Australian Greens Victoria)
  Warrandyte District:
    - BURNSIDE, Mark (One Nation Victoria)
    - MURADIAN, Vanessa (Australian Greens Victoria)
    - PATERSON, Rebecca (Australian Labor Party - Victorian Branch)
    - SCHWAB, Caleb (Libertarian Party (formerly Liberal Democrats))
    - STANLEY, John (Victorian Socialists)
    - WERNER, Nicole (Liberal Party of Australia - Victorian Division)
  Wendouree District:
    - ADDISON, Juliana (Australian Labor Party - Victorian Branch)
    - BURNS, Ellen (Australian Greens Victoria)
    - BYRNE, Ruth (Family First Victoria)
    - COLLINS, Melissa (Animal Justice Party)
    - MEAGHER, Chris (Victorian Socialists)
    - ROBINSON, Stuart (One Nation Victoria)
    - RONAN, Gav (Liberal Party of Australia - Victorian Division)
  Werribee District:
    - CLARK, Reece (Liberal Party of Australia - Victorian Division)
    - EMERSON, Matt (Family First Victoria)
    - HOPPER, Paul (The West Party)
    - KAYAGURLA, Sandhya (The Republican Make Australia Great Again)
    - KUMAR, Tushar (Australian Greens Victoria)
    - LISTER, John (Australian Labor Party - Victorian Branch)
    - MUNRO, Sue (Victorian Socialists)
    - ORCHARD, Jeremy (Democratic Labour Party (DLP))
    - PATERAS, Paul (One Nation Victoria)
    - RAIZADA, Monica Sharma
  Williamstown District:
    - BRIFFA, Tony
    - GANNON, Gill (The West Party)
    - HOCKING, Ben (Australian Greens Victoria)
    - HORNE, Melissa (Australian Labor Party - Victorian Branch)
    - LINDEMANN, Paul (Liberal Party of Australia - Victorian Division)
    - LOUGHNAN, Catherine (One Nation Victoria)
    - MARTIN, Oskar (Victorian Socialists)
    - O'REGAN, Bruce (Family First Victoria)
    - YARRA, Sagar Reddy (The Republican Make Australia Great Again)
  Yan Yean District:
    - BELL, Andrew (Victorian Socialists)
    - CHEERS, Troy (Libertarian Party (formerly Liberal Democrats))
    - DOW, Amanda (Liberal Party of Australia - Victorian Division)
    - HALL, James (Family First Victoria)
    - JOHNSON, Jeremy (One Nation Victoria)
    - KATHAGE, Lauren (Australian Labor Party - Victorian Branch)
    - MOHAMMED, Gufran (Australian Greens Victoria)
    - OKATAN, Sinan (Animal Justice Party)
  Eastern Victoria Region, groups:
    - Affordable Housing Now – Sustainable Australia Party
    - Animal Justice Party
    - Australian Labor Party
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal / The Nationals
    - One Nation Victoria
    - Shooters, Fishers and Farmers Party Victoria
    - The Greens
    - Victorian Socialists
    - Unnamed group (PITT, Ant; COXALL, Kate)
  North-Eastern Metropolitan Region, groups:
    - Affordable Housing Now – Sustainable Australia Party
    - Australian Democrats
    - Australian Labor Party
    - Family First
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal
    - Libertarian (formerly Liberal Democrats)
    - One Nation Victoria
    - The Greens
    - Victorian Socialists
    - Unnamed group (CHOW, Wai Man Raymond; CHOW, Yeung Yee Big Lily)
  Northern Metropolitan Region, groups:
    - Affordable Housing Now – Sustainable Australia Party
    - Australian Democrats
    - Australian Labor Party
    - Family First
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal
    - One Nation Victoria
    - Socialist Alliance
    - The Greens
    - Victorian Socialists
    - Unnamed group (HAWLI, Bassima; DRAPANIOTIS, Anastasia; DANDACH, Abir; GUNGORMUS, Selin)
    - Unnamed group (PEACH, Morgan; BYRNE, Peter)
  Northern Metropolitan Region, ungrouped candidates:
    - RAZOS, Peter
  Northern Victoria Region, groups:
    - Affordable Housing Now – Sustainable Australia Party
    - Animal Justice Party
    - Australian Labor Party
    - Citizens Party
    - Family First
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal / The Nationals
    - One Nation Victoria
    - Shooters, Fishers and Farmers Party Victoria
    - The Greens
    - Victorian Socialists
    - Unnamed group (WHITE, Kate; GREEN, Alex)
  Northern Victoria Region, ungrouped candidates:
    - McHUGH, Nick
  South-Eastern Metropolitan Region, groups:
    - Affordable Housing Now – Sustainable Australia Party
    - Australian Democrats
    - Australian Labor Party
    - Christian Alliance Party - Reform AU
    - Citizens Party
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal
    - Libertarian (formerly Liberal Democrats)
    - One Nation Victoria
    - The Greens
    - Victorian Socialists
  South-Eastern Metropolitan Region, ungrouped candidates:
    - ABEYSINGHE, Susantha
  Southern Metropolitan Region, groups:
    - Affordable Housing Now – Sustainable Australia Party
    - Australian Democrats
    - Australian Labor Party
    - Family First
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal
    - One Nation Victoria
    - The Greens
    - Victorian Socialists
    - Unnamed group (LOWE, Melissa; NESS, Jess)
  Western Metropolitan Region, groups:
    - Affordable Housing Now – Sustainable Australia Party
    - Australian Democrats
    - Australian Labor Party
    - Family First
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal
    - One Nation Victoria
    - The Greens
    - The Republican
    - The West Party
    - Victorian Socialists
  Western Metropolitan Region, ungrouped candidates:
    - RAIZADA, Rakesh
  Western Victoria Region, groups:
    - Affordable Housing Now – Sustainable Australia Party
    - Australian Democrats
    - Australian Labor Party
    - Family First
    - Labour DLP
    - Legalise Cannabis Victoria
    - Liberal / The Nationals
    - Libertarian (formerly Liberal Democrats)
    - One Nation Victoria
    - Shooters, Fishers and Farmers Party Victoria
    - Socialist Alliance
    - The Greens
    - The Republican
    - Victorian Socialists
    - Unnamed group (MORIARTY, Aleta; DENTON, Timothy)
  Western Victoria Region, ungrouped candidates:
    - FISHER, Eve
```

## Appendix C. Full example: the 2026 Nepean District by-election

### C.1 About this example

This is a complete draw request for the Nepean District by-election, the most recent Victorian state by-election. Polling day was Saturday 2 May 2026. [3] It has a single draw, written in the style suggested in the [style guide](03-Style-guide.md).

- **Entries** are the eight candidates and their parties as the VEC published them in the by-election's results. [4] They are listed here in alphabetical order. HUTCHISON, Tracee had no party, so that entry is the name only (style guide, section 3).
- **The seed sources are illustrative.** No verifiable draw was held. The times are 1 pm on Friday 10 April 2026, when the VEC's ballot draw began, after nominations closed at noon. [5] Daylight saving had ended on Sunday 5 April, so this is 1 pm Australian Eastern Standard Time; the request is still written simply as Melbourne local time (section 5.1). The Bitcoin block is the first one mined after that time.

### C.2 The draw request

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

## Sources for the appendices

1. South Gippsland Sentinel-Times, [Nationals Brett Tessari draws top spot on ballot paper](https://sgst.com.au/news/nationals-brett-tessari-draws-top-spot-on-ballot-paper), November 2022: nominations closed at 12 noon on Friday 11 November 2022, and the VEC held its ballot draws that afternoon.
2. Victorian Electoral Commission, [Become a state election candidate](https://vec.vic.gov.au/candidates-and-parties/become-a-state-election-candidate): nominations for the 2026 election closed at 12 noon on Monday 9 November 2026, and the ballot draws were held that afternoon.
3. Victorian Electoral Commission, [State by-elections timeline](https://www.vec.vic.gov.au/results/state-election-results/state-by-elections-timeline): Nepean District by-election, Saturday 2 May 2026. Read 19 December 2026.
4. Victorian Electoral Commission, [Nepean District results](https://www.vec.vic.gov.au/results/state-election-results/state-by-elections-timeline/nepean-by-election-results/results-by-district/nepean-district-results), first preference results. Read 19 December 2026.
5. Victorian Electoral Commission, [2026 Nepean District by-election service plan](https://www.vec.vic.gov.au/-/media/ccebb2fe5a34487fa7b4e7ba2d28432b.pdf), Appendix 1, Election timeline: "FRI 10 APR … CLOSE OF NOMS (12 noon) with EM ballot draw from 1pm".
