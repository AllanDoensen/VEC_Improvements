# Candidates

Every candidate at the 2018, 2022 and 2026 Victorian state elections, by electorate, in ballot paper order, built from the VEC's published data.

## Files

| File | Candidates | Assembly (districts) | Council (regions) |
| --- | --- | --- | --- |
| `candidates_2018.csv` | 887 | 507 in 88 districts | 380 in 8 regions |
| `candidates_2022.csv` | 1,196 | 742 in 88 districts | 454 in 8 regions |
| `candidates_2026.csv` | 1,037 | 734 in 88 districts | 303 in 8 regions |
| `build_candidates.py` | The script that builds the CSV files from the VEC's data. | | |

## Columns

| Column | Meaning |
| --- | --- |
| `year` | Election year. |
| `house` | `Assembly` (Legislative Assembly, lower house) or `Council` (Legislative Council, upper house). |
| `electorate` | District or region name, as the VEC writes it, for example `Albert Park District` or `Eastern Victoria Region`. |
| `position` | The candidate's place in the VEC's list for that electorate, starting at 1. This is the ballot paper order: see "How reliable is the order?" below. |
| `candidate` | Name as the VEC writes it: `SURNAME, Given names`. |
| `party` | Party as the VEC's source writes it. Blank for independents and candidates with no party. |

## Sources

| Year | Source |
| --- | --- |
| 2018 | The VEC's archived 2018 results pages, one per district and region, linked from [2018 state election results](https://www.vec.vic.gov.au/results/state-election-results/2018-state-election). Candidates and parties are taken from each page's first preference table. |
| 2022 | The VEC's [2022 results pages](https://www.vec.vic.gov.au/se22), one per district and region, from each page's first preference table. Also the VEC's 2022 district results spreadsheet, used to check the order. |
| 2026 | The VEC's candidate information spreadsheet for the 2026 election, dated 9 November 2026 at 7:58 pm, after the ballot draw. Linked from the VEC's 2026 election downloads page. |

The 2026 spreadsheet also lists each candidate's contact person, with phone numbers and email addresses. **None of those are included here.** The script reads only the electorate, name and party.

## How reliable is the order?

- **2022 districts: confirmed.** The VEC's 2022 district results spreadsheet has a "Ballot order" column. The results page order matches it in all 87 districts it covers. (Two surnames are misspelt in the spreadsheet, "Mclea" for McLEAN and "Christo" for CHRISTOE, but the order agrees.)
- **2026 districts: checked by sample.** The spreadsheet order matches the VEC's 2026 results pages in all 12 districts checked.
- **2018, 2022 regions and 2026 regions: not directly confirmed.** They come from the same kind of VEC pages or file, so they're very likely in ballot order, but no separate check was possible.
- **Regions:** candidates are listed group by group, in group order, then ungrouped candidates. The group letters (A, B, C ...) aren't included, because the sources don't give them.

## Things to know

- **Party names aren't standardised.** They're kept exactly as each source writes them, so the same party can appear differently across years and even within a year (2018 is in capitals, and 2026 uses full registered names such as "Liberal Party of Australia - Victorian Division"). Standardise them before comparing parties across years.
- **Narracan, 2022.** The 2022 election in Narracan District failed after a candidate died, and a supplementary election was held on 28 January 2023. The 2022 file has the candidates from that supplementary election. That's why its Assembly count (742) differs from the 740 the VEC reports for the November 2022 election.
## Rebuilding the files

The script downloads the VEC's pages and files and rebuilds the three CSVs. It checks that the 2022 order matches the VEC's ballot order, and that each 2026 seat has the number of candidates the VEC's file states.

```bash
python3 -m venv ~/vec-venv
~/vec-venv/bin/pip install xlrd openpyxl
~/vec-venv/bin/python Data/Candidates/build_candidates.py ~/vec-cache
```

Use a cache folder outside this repository (the script refuses one inside it), because the downloaded 2026 file contains contact details. Tested with Python 3.12, xlrd 2.0.2 and openpyxl 3.1.5. If the VEC moves or changes its pages, the script will need updating.
