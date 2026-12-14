# Candidates

Every candidate at the 2018, 2022 and 2026 Victorian state elections, by electorate, built from the VEC's published data.

## Files

There are two kinds of file for each year:

- **YAML: input for a ballot draw.** The candidates for each seat, as they'd be known when nominations close, in a fixed alphabetical order. They don't include the ballot order, because that's what a draw produces.
- **CSV: the historical record.** The same candidates, plus the ballot position each one actually got, and in regions, their group's letter and name. This is useful for checking a new draw method, or for analysing past elections.

| Year | YAML (draw input) | CSV (record, with ballot order) | Candidates | Assembly (districts) | Council (regions) |
| --- | --- | --- | --- | --- | --- |
| 2018 | `candidates_2018.yaml` | `candidates_2018.csv` | 887 | 507 in 88 districts | 380 in 8 regions |
| 2022 | `candidates_2022.yaml` | `candidates_2022.csv` | 1,196 | 742 in 88 districts | 454 in 8 regions |
| 2026 | `candidates_2026.yaml` | `candidates_2026.csv` | 1,037 | 734 in 88 districts | 303 in 8 regions |

The C# program in [`BuildCandidates/`](BuildCandidates/) builds both from the VEC's data, so they always list the same candidates. Don't edit the data files by hand: change the program and rebuild.

In both, seats are in alphabetical order. In the CSV, and in each district in the YAML, **candidates are in alphabetical order** (ignoring case and accents; the exact rule is the draw program's [candidate order](../../Code/VerifiableDraw/ReadMe.md#candidate-order)). For a draw input, a fixed order like this matters: a draw program numbers what it draws in the order it reads it, so everyone must start from the same list to get the same result.

A region's draw is of its **groups** (the columns above the line), then of its **ungrouped candidates**, so the YAML lists each region that way: its groups in the draw program's [group order](../../Code/VerifiableDraw/ReadMe.md#group-order) (alphabetical by name, groups without a name last), each with its candidates in the order the group lodged them, then its ungrouped candidates in alphabetical order. A group's own order isn't drawn, so it's taken from the actual ballot paper.

## YAML structure

```yaml
year: 2022
source: "VEC 2022 results pages, ..."
assembly:                          # Legislative Assembly (lower house)
  "Albert Park District":
    candidates:
      - name: "ANTUNOVIC, Elizabeth"
        party: "Freedom Party of Victoria"
      - name: "DRAGWIDGE, Georgie"   # independent: no party field
council:                           # Legislative Council (upper house)
  "Eastern Victoria Region":
    groups:
      - name: "Liberal / The Nationals"
        candidates:                  # in the order the group lodged them
          - name: "HEATH, Renee"
            party: "Liberal Party of Australia - Victorian Division"
          ...
      - name:                        # a group without a name: nothing after name:
        candidates:
          ...
    ungrouped:                       # only if the region has any
      ...
```

| Field | Meaning |
| --- | --- |
| `year` | Election year. |
| `source` | Where the data came from. |
| `assembly`, `council` | The two houses. Each maps electorate names (as the VEC writes them, e.g. `Albert Park District`) to that seat's details. |
| `groups` | A region's groups. `name` is the name printed above the group's column, as the VEC writes it. A group without one has `name:` with nothing after it. |
| `ungrouped` | A region's candidates who aren't in a group. |
| `note` | Present only where something about a seat needs explaining (Narracan, 2022). |
| `name` | Name as the VEC writes it: `SURNAME, Given names`. |
| `party` | Party as the VEC's source writes it. Left out for independents and candidates with no party. |

Every text value is in double quotes, so YAML can't misread a value such as `NO` as anything but text.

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
- **Regions: ungrouped candidates.** In 2018 Western Metropolitan Region, the votes received spreadsheet lists its two ungrouped candidates (GRIMA and MAJDLIK) in the opposite order from the results page. The spreadsheet may simply list them alphabetically. The results page's order is kept for `ballot_position`. This doesn't affect the draw input, which lists ungrouped candidates alphabetically.

## Things to know

- **Party names aren't standardised.** They're kept exactly as each source writes them, so the same party can appear differently across years and even within a year (2018 is in capitals, and 2026 uses full registered names such as "Liberal Party of Australia - Victorian Division"). Standardise them before comparing parties across years.
- **Narracan, 2022.** The 2022 election in Narracan District failed after a candidate died, and a supplementary election was held on 28 January 2023. The 2022 file has the candidates from that supplementary election. That's why its Assembly count (742) differs from the 740 the VEC reports for the November 2022 election.
## Rebuilding the files

The program downloads the VEC's pages and files and rebuilds the YAML and CSV files. It checks that the 2022 order matches the VEC's ballot order, and that each 2026 seat has the number of candidates the VEC's file states. It sorts candidates with the draw program's own [candidate order](../../Code/VerifiableDraw/ReadMe.md#candidate-order) code, and runs the draw program's [input checks](../../Code/VerifiableDraw/ReadMe.md#checking-the-input-file) on every YAML file before writing it, so the files are always ready to draw.

```bash
dotnet run --project BallotDraw/Data/Candidates/BuildCandidates -- ~/vec-cache
```

It needs the .NET SDK (see [`Setup/`](../../Setup/)) and uses the ExcelDataReader package to read the VEC's spreadsheets; `dotnet run` fetches the package automatically. Files already in the cache folder aren't downloaded again.

Use a cache folder outside this repository (the program refuses one inside it), because the downloaded 2026 files contain contact details. If the VEC moves or changes its pages, the program will need updating.

The program was first written in Python and then rewritten in C#, so that the repository uses one language. The C# version gives byte-identical CSV and YAML files (apart from the line naming the program that built them), both from the cached downloads and from a fresh download.

| File | What it is |
| --- | --- |
| `BuildCandidates/Program.cs` | Downloads the VEC's data, reads each year, checks it, and writes the YAML and CSV files. |
| `BuildCandidates/CandidateText.cs` | Text rules: matching names between sources, and writing CSV and YAML values. |
| `BuildCandidates/Html.cs` | Just enough HTML reading to get the candidate tables and headings from the VEC's results pages. |
| `BuildCandidates/BuildCandidates.csproj` | The .NET project file (targets .NET 10, uses ExcelDataReader 3.9.0). |
| `BuildCandidates/Tests/` | xUnit tests for the text rules and HTML reading. They use small made-up examples and don't download anything. Run them from `BallotDraw/` with `dotnet test --project Data/Candidates/BuildCandidates/Tests`. |
