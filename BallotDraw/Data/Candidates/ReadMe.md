# Candidates

Every candidate at the 2018, 2022 and 2026 Victorian state elections, by electorate, built from the VEC's published data.

## Files

There are two kinds of file for each year:

- **Draw request: the candidates as nominated, ready to draw.** A [draw request](../../UserDoc/02-Writing-the-draw-request.md) for the whole election, in the style the [style guide](../../UserDoc/03-Style-guide.md) suggests, with the candidates as they'd be known when nominations close. The draw program can check, publish and draw it. It doesn't include the ballot order, because that's what a draw produces.
- **CSV: the historical record.** The same candidates, plus the ballot position each one actually got, and in regions, their group's letter and name. This is useful for checking a new draw method, or for analysing past elections.

| Year | Draw request | CSV (record, with ballot order) | Candidates | Assembly (districts) | Council (regions) |
| --- | --- | --- | --- | --- | --- |
| 2018 | `candidates_2018.request.yaml` | `candidates_2018.csv` | 887 | 507 in 88 districts | 380 in 8 regions |
| 2022 | `candidates_2022.request.yaml` | `candidates_2022.csv` | 1,196 | 742 in 88 districts | 454 in 8 regions |
| 2026 | `candidates_2026.request.yaml` | `candidates_2026.csv` | 1,037 | 734 in 88 districts | 303 in 8 regions |

The C# program in [`BuildCandidates/`](BuildCandidates/) builds both from the VEC's data, so they always list the same candidates. Don't edit the data files by hand: change the program and rebuild.

## The draw requests

Each has one draw for each district, and for each region a groups draw and an ungrouped candidates draw (left out when the region has no ungrouped candidates), named and written as the [style guide](../../UserDoc/03-Style-guide.md) suggests:

```yaml
# Draw request for the 2022 Victorian state election.
# Example only: the seed sources are illustrative.
# Made by BuildCandidates from candidates_2022.csv: edit that, not this file.
election: 2022 Victorian State Election
prepared_from: VEC 2022 results pages (first preference tables), checked against ...

seed:
  manual: 2022-11-11 16:00
  manual_form: 10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn

draws:
  Albert Park District:
    - ANTUNOVIC, Elizabeth (Freedom Party of Victoria)
    - DRAGWIDGE, Georgie
    ...
  Eastern Victoria Region, groups:
    - Angry Victorians Party
    ...
  Eastern Victoria Region, ungrouped candidates:
    - O'BRIEN, John
```

- **Entries.** A district candidate is `SURNAME, Given names (Party)`, or the name alone with no party, with the party as the VEC's source writes it. A group is its name, or `Unnamed group` and its candidates' names, in the order the group lodged them. An ungrouped candidate is the name alone.
- **Order.** Districts, then regions, alphabetically. In each draw the entries are in alphabetical order (ignoring case and accents; the exact rule is `CandidateText.ComparePeople` in [`BuildCandidates/CandidateText.cs`](BuildCandidates/CandidateText.cs)), and groups with a name come before groups without one (`CandidateText.CompareGroups`). The draw program puts draws and entries in its own fixed order, so this order is only for reading.
- **Notes.** Narracan District, 2022, has a note explaining why its candidates are those of the 2023 supplementary election.
- **The seed sources are illustrative.** No verifiable draw was held at these elections. The times are 4 pm on the day nominations closed, the afternoon of the VEC's ballot draws.

| Year | Seed sources | Why |
| --- | --- | --- |
| 2018 | A [public manual draw](../../UserDoc/02-Writing-the-draw-request.md#54-a-public-manual-draw), 9 November 2018, 4 pm | See the [2018 example](../../UserDoc/Examples/state-2018/). Nominations closed on Friday 9 November 2018 [1], and the draw is held "as soon as practicable after noon on the final nomination day" [2]. The program can't use the internet sources as they were then: drand's quicknet chain began in August 2023 and Ethereum's random value in September 2022, NIST's 2018 pulses are in an older form, and Bitcoin blocks then had less proof of work than the program requires. |
| 2022 | A public manual draw, 11 November 2022, 4 pm | See the [2022 example](../../UserDoc/Examples/state-2022/). drand's chain didn't exist yet, and NIST's 2022 certificate chains to a root certificate authority that is no longer trusted, so the program can't check it. |
| 2026 | NIST, drand and Ethereum 9 November 2026, 4 pm; Bitcoin block 975134 | See the [2026 example](../../UserDoc/Examples/state-2026/). The Bitcoin block is the first one mined after that time. |

Each public manual draw is described as `10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn`. The numbers used to make the test files in [`Code/VerifiableDraw/Tests/TestData/`](../../Code/VerifiableDraw/Tests/TestData/) were made up for the example: no such draw was held.

The draw requests are also the user guides' state election [examples](../../UserDoc/Examples/), apart from the line saying they were made by BuildCandidates. Each example adds the published draw file and the draw result made from it. A test checks that the requests stay the same.

## CSV columns

`year`, `house` (`Assembly` or `Council`), `electorate`, `candidate`, `party` (blank for no party), `group` (in regions, the letter of the candidate's group, such as `C`; blank in districts and for ungrouped candidates), `group_name` (the name above that group's column; blank for a group without one), and `ballot_position`: the place on the ballot paper the candidate actually got, 1 = top. See "How reliable is the order?" below.

## Sources

| Year | Source |
| --- | --- |
| 2018 | The VEC's archived 2018 results pages, one per district and region, linked from [2018 state election results](https://www.vec.vic.gov.au/results/state-election-results/2018-state-election). Candidates and parties are taken from each page's first preference table. Groups come from each region's "votes received" spreadsheet, linked from its page. |
| 2022 | The VEC's [2022 results pages](https://www.vec.vic.gov.au/se22), one per district and region, from each page's first preference table. Also the VEC's 2022 district results spreadsheet, used to check the order. Groups come from each region's "votes received" spreadsheet, linked from its page. |
| 2026 | The VEC's candidate information spreadsheet for the 2026 election, dated 9 November 2026 at 7:58 pm, after the ballot draw. Linked from the VEC's 2026 election downloads page. Groups come from each region's "nominations" page on the VEC's website (for example, [Eastern Victoria Region](https://www.vec.vic.gov.au/electoral-boundaries/state-regions/eastern-victoria-region/nominations)), which lists each group with its letter, name and candidates. |

The 2026 spreadsheet and nominations pages also list each candidate's contact person, with phone numbers and email addresses. **None of those are included here.** The program reads only the electorate, name, party and group: from the nominations pages, it reads only the group headings and the lines that are exactly a candidate's name.

## How reliable is the order?

- **2022 districts: confirmed.** The VEC's 2022 district results spreadsheet has a "Ballot order" column. The results page order matches it in all 87 districts it covers. (Two surnames are misspelt in the spreadsheet, "Mclea" for McLEAN and "Christo" for CHRISTOE, but the order agrees.)
- **2026 districts: checked by sample.** The spreadsheet order matches the VEC's 2026 results pages in all 12 districts checked.
- **2018, 2022 regions and 2026 regions: not directly confirmed.** They come from the same kind of VEC pages or file, so they're very likely in ballot order, but no separate check was possible.
- **Regions: groups.** Each region's group listing must contain exactly the same candidates as the results page or spreadsheet, and its grouped candidates must be in the same order, or the build stops. So the ballot positions and the groups agree.
- **Regions: ungrouped candidates.** In 2018 Western Metropolitan Region, the votes received spreadsheet lists its two ungrouped candidates (GRIMA and MAJDLIK) in the opposite order from the results page. The spreadsheet may simply list them alphabetically. The results page's order is kept for `ballot_position`. This doesn't affect the draw requests, which list ungrouped candidates alphabetically.

## Things to know

- **Party names aren't standardised.** They're kept exactly as each source writes them, so the same party can appear differently across years and even within a year (2018 is in capitals, and 2026 uses full registered names such as "Liberal Party of Australia - Victorian Division"). Standardise them before comparing parties across years.
- **Narracan, 2022.** The 2022 election in Narracan District failed after a candidate died, and a supplementary election was held on 28 January 2023. The 2022 file has the candidates from that supplementary election. That's why its Assembly count (742) differs from the 740 the VEC reports for the November 2022 election.
## Rebuilding the files

The program downloads the VEC's pages and files and rebuilds the CSV files and the draw requests. It checks that the 2022 order matches the VEC's ballot order, and that each 2026 seat has the number of candidates the VEC's file states. It checks that every electorate, name, party and group name is tidy text by the draw program's [rules](../../Code/VerifiableDraw/ReadMe.md#text-tidying-and-order), and runs the draw program's own checks on every draw request before writing it, so the files are always ready to publish.

```bash
dotnet run --project BallotDraw/Data/Candidates/BuildCandidates -- ~/vec-cache
```

It needs the .NET SDK (see [`Setup/`](../../Setup/)) and uses the ExcelDataReader package to read the VEC's spreadsheets; `dotnet run` fetches the package automatically. Files already in the cache folder aren't downloaded again.

Use a cache folder outside this repository (the program refuses one inside it), because the downloaded 2026 files contain contact details. If the VEC moves or changes its pages, the program will need updating.

To rebuild only the draw requests, from the CSV files already here, without downloading anything:

```bash
dotnet run --project BallotDraw/Data/Candidates/BuildCandidates -- --from-csv
```

The program was first written in Python and then rewritten in C#, so that the repository uses one language. The C# version gave byte-identical CSV files (and the candidate YAML files used before the draw requests), both from the cached downloads and from a fresh download.

| File | What it is |
| --- | --- |
| `BuildCandidates/Program.cs` | Downloads the VEC's data, reads each year, checks it, and writes the CSV files and draw requests. |
| `BuildCandidates/CandidateText.cs` | Text rules: matching names between sources, reading and writing CSV, the order of the lists, and writing entries and values in a draw request. |
| `BuildCandidates/Html.cs` | Just enough HTML reading to get the candidate tables and headings from the VEC's results pages. |
| `BuildCandidates/BuildCandidates.csproj` | The .NET project file (targets .NET 10, uses ExcelDataReader 3.9.0, and the draw program for its text rules and checks). |
| `BuildCandidates/Tests/` | xUnit tests for the text rules and HTML reading, using small made-up examples, and for the data files: each draw request passes the draw program's checks and has every candidate, the requests are the user guides' examples, and the CSV files are in order. They don't download anything. Run them from `BallotDraw/` with `dotnet test --project Data/Candidates/BuildCandidates/Tests`. |

## References

[1] Wikipedia, [2018 Victorian state election](https://en.wikipedia.org/wiki/2018_Victorian_state_election), "Key dates": "9 November: Close of nominations for independent candidates" (party candidates closed on 8 November). Read 20 December 2026.

[2] *Electoral Act 2002* (Vic), section 74(1). See [`BallotDraw/ReadMe.md`](../../ReadMe.md), reference [4].
