#!/usr/bin/env python3
"""Build the candidate lists in this directory from the VEC's published data.

Usage:
    python3 build_candidates.py CACHE_DIR

CACHE_DIR is a working directory for the downloaded VEC files. It should be
outside this repository: the VEC's 2026 candidate file includes contact
details (phone numbers, email addresses), which must not be committed.
This script reads only the electorate, candidate name and party from it.

Writes candidates_YEAR.yaml and candidates_YEAR.csv for each year.
Needs the Python packages xlrd and openpyxl. See ReadMe.md.
"""

import csv
import html
import os
import re
import sys
import json
import time
import unicodedata
import urllib.request
from html.parser import HTMLParser

VEC = "https://www.vec.vic.gov.au"
BLOB_2018 = ("https://itsitecoreblobvecprd01.blob.core.windows.net"
             "/public-files/historical-results/state2018")
RESULTS_2022 = VEC + "/results/state-election-results/2022-state-election-results"
NARRACAN_2022 = (VEC + "/results/state-election-results/state-by-elections-timeline"
                 "/narracan-district-supplementary-election-results")
FILE_2022_DISTRICTS = VEC + "/-/media/c4665365795d431e811d0ce818e373d4.xlsx"
FILE_2026_CANDIDATES = VEC + "/-/media/f487c2abe7274ed4b5bb60daa2b001ad.xls"

OUT_DIR = os.path.dirname(os.path.abspath(__file__))
FIELDS = ["year", "house", "electorate", "candidate", "party", "ballot_position"]

SOURCES = {
    2018: "VEC archived 2018 results pages, one per district and region "
          "(first preference tables)",
    2022: "VEC 2022 results pages, one per district and region "
          "(first preference tables); order checked against the VEC's 2022 "
          "district results spreadsheet",
    2026: "VEC candidate information spreadsheet, 9 November 2026, 7:58 pm "
          "(after the ballot draw)",
}
NOTES = {
    2022: {"Narracan District":
           "The 2022 election failed after a candidate died. These are the "
           "candidates at the supplementary election on 28 January 2023."},
}


# ---------------------------------------------------------------- download

def fetch(url, path):
    """Download url to path, unless it's already there."""
    if os.path.exists(path):
        return path
    os.makedirs(os.path.dirname(path), exist_ok=True)
    req = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"})
    with urllib.request.urlopen(req, timeout=60) as r, open(path, "wb") as f:
        f.write(r.read())
    time.sleep(0.3)  # be gentle with the VEC's servers
    return path


def read_text(path):
    with open(path, encoding="utf-8", errors="replace") as f:
        return f.read()


# ------------------------------------------------------------ HTML tables

class TableParser(HTMLParser):
    """Collects every table on a page as a list of rows of cell text."""

    def __init__(self):
        super().__init__()
        self.tables, self.row, self.cell = [], None, None

    def handle_starttag(self, tag, attrs):
        if tag == "table":
            self.tables.append([])
        elif tag == "tr" and self.tables:
            self.row = []
        elif tag in ("td", "th") and self.row is not None:
            self.cell = []

    def handle_endtag(self, tag):
        if tag in ("td", "th") and self.cell is not None:
            self.row.append(" ".join("".join(self.cell).split()))
            self.cell = None
        elif tag == "tr" and self.row is not None:
            self.tables[-1].append(self.row)
            self.row = None

    def handle_data(self, data):
        if self.cell is not None:
            self.cell.append(data)


def first_preference_rows(page):
    """Candidate and party from the first table headed '1st pref'.

    Rows are returned in the order the page lists them.
    """
    p = TableParser()
    p.feed(page)
    for table in p.tables:
        if table and any("1st pref" in c for c in table[0]):
            rows = []
            for r in table[1:]:
                if len(r) >= 4:
                    rows.append((r[0], r[1]))
                elif len(r) == 3:  # some pages leave out the party cell
                    rows.append((r[0], ""))
            return rows
    raise ValueError("no first preference table found")


def page_title(page, suffix):
    """The electorate name: the first h1 or h2 heading that, after removing
    suffix, ends in 'District' or 'Region'."""
    for m in re.finditer(r"<h([12])[^>]*>(.*?)</h\1>", page, re.S):
        title = html.unescape(re.sub(r"<[^>]+>", "", m.group(2))).strip()
        title = re.sub(suffix, "", title, flags=re.I).strip()
        if title.endswith(" District") or title.endswith(" Region"):
            return title
    raise ValueError("no electorate heading found")


# ------------------------------------------------------------- each year

def year_2018(cache):
    summary = read_text(fetch(BLOB_2018 + "/summary.html", f"{cache}/2018/summary.html"))
    pages = sorted(set(re.findall(r'href="([a-z-]+(?:district|region)\.html)"', summary)))
    rows = []
    for name in pages:
        page = read_text(fetch(f"{BLOB_2018}/{name}", f"{cache}/2018/{name}"))
        electorate = page_title(page, r"\s*$")
        house = "Assembly" if electorate.endswith("District") else "Council"
        for i, (cand, party) in enumerate(first_preference_rows(page), 1):
            rows.append([2018, house, electorate, i, cand, party])
    return rows


def year_2022(cache):
    # The VEC's 2022 results page links to every district and region page.
    index = read_text(fetch(VEC + "/se22", f"{cache}/2022/index.html"))
    links = sorted(set(re.findall(
        r'href="/results/state-election-results/2022-state-election-results/'
        r'results-by-(?:district|region)/([a-z-]+-(?:district|region)-results)"', index)))
    urls = []
    for slug in links:
        kind = "district" if slug.endswith("-district-results") else "region"
        urls.append((f"{RESULTS_2022}/results-by-{kind}/{slug}", slug))
    # Narracan's 2022 election failed and was held as a supplementary
    # election on 28 January 2023, so its results are on a separate page.
    urls.append((NARRACAN_2022, "narracan-district-supplementary-election-results"))

    rows = []
    for url, slug in urls:
        page = read_text(fetch(url, f"{cache}/2022/{slug}.html"))
        electorate = page_title(page, r"\s*(supplementary election )?results$")
        house = "Assembly" if electorate.endswith("District") else "Council"
        for i, (cand, party) in enumerate(first_preference_rows(page), 1):
            rows.append([2022, house, electorate, i, cand, party])
    check_2022_ballot_order(cache, rows)
    return rows


def check_2022_ballot_order(cache, rows):
    """Check page order against the 'Ballot order' column of the VEC's
    2022 district results spreadsheet, which has it for 87 districts."""
    import openpyxl
    path = fetch(FILE_2022_DISTRICTS, f"{cache}/2022/district-results.xlsx")
    ws = openpyxl.load_workbook(path, read_only=True).worksheets[0]
    official = {}
    for r in ws.iter_rows(min_row=2, values_only=True):
        if r[0] and isinstance(r[5], int) and r[5] < 900:
            official.setdefault(r[0] + " District", {})[r[5]] = r[4]
    def same_person(listed, full):
        # listed is "SIRNINGER RANKIN, Nadia"; full is "Nadia Sirninger Rankin".
        # Returns "exact", "close" (first name matches and the surnames
        # start the same: the spreadsheet has a few cut-short or misspelt
        # surnames) or None.
        surname, given = [x.strip().lower() for x in listed.split(",", 1)]
        full = " ".join(full.split()).lower()
        if full.endswith(surname):
            return "exact"
        if full.split()[0] == given.split()[0] and \
                full.split()[-1][:4] == surname.split()[-1][:4]:
            return "close"
        return None
    checked = 0
    for electorate, order in official.items():
        listed = [r for r in rows if r[2] == electorate]
        if len(listed) != len(order):
            raise SystemExit(f"2022 candidate count mismatch: {electorate}")
        for pos, name in order.items():
            match = same_person(listed[pos - 1][4], name)
            if match is None:
                raise SystemExit(f"2022 ballot order mismatch: {electorate} {pos}")
            if match == "close":
                print(f"  note: {electorate} {pos}: page '{listed[pos - 1][4]}', "
                      f"spreadsheet '{name}'")
        checked += 1
    print(f"2022: page order matches the VEC's ballot order in {checked} districts")


def year_2026(cache):
    import xlrd
    path = fetch(FILE_2026_CANDIDATES, f"{cache}/2026/candidates.xls")
    sheet = xlrd.open_workbook(path).sheet_by_index(0)
    rows, expected = [], {}
    electorate, house, header, pos = None, None, None, 0
    for r in range(sheet.nrows):
        v = [str(x).strip() for x in sheet.row_values(r)]
        if v[0].endswith(" District") or v[0].endswith(" Region"):
            electorate, header, pos = v[0], None, 0
            house = "Assembly" if v[0].endswith("District") else "Council"
        elif electorate and v[0].startswith("("):
            # e.g. "(1 vacancy, 7 candidates)"
            expected[electorate] = int(re.search(r"(\d+) candidates?", v[0]).group(1))
        elif electorate and v[0] == "Candidates":
            header = v
        elif header and v[0]:
            pos += 1
            party = v[header.index("RPP Name")]
            # Only the name and party are kept. The contact columns are not read.
            rows.append([2026, house, electorate, pos, v[0], party])
    for e, n in expected.items():
        got = sum(1 for r in rows if r[2] == e)
        if got != n:
            raise SystemExit(f"2026: {e} has {got} candidates, file says {n}")
    return rows


# ------------------------------------------------------------------ main

def sort_key(row):
    """Alphabetical by name, ignoring case and accents: "McLEAN" sorts as
    "mclean", and "DOLEJŠÍ" as "dolejsi"."""
    name = unicodedata.normalize("NFKD", row[4])
    return "".join(c for c in name if not unicodedata.combining(c)).lower()


def q(value):
    """A YAML string in double quotes. JSON's string format is valid YAML,
    and quoting every string stops YAML reading values like "NO" or "1e3"
    as anything but text."""
    return json.dumps(value, ensure_ascii=False)


def write_yaml(path, year, rows):
    lines = [
        f"# Candidates at the {year} Victorian state election.",
        "# Input for a ballot draw: within each seat, candidates are in",
        "# alphabetical order. The actual ballot order is in the CSV file.",
        "# party is left out for independents and candidates with no party.",
        "# Built by build_candidates.py: edit that, not this file.",
        f"year: {year}",
        f"source: {q(SOURCES[year])}",
    ]
    for house, key in (("Assembly", "assembly"), ("Council", "council")):
        lines.append(f"{key}:")
        for seat in sorted({r[2] for r in rows if r[1] == house}):
            lines.append(f"  {q(seat)}:")
            note = NOTES.get(year, {}).get(seat)
            if note:
                lines.append(f"    note: {q(note)}")
            lines.append("    candidates:")
            for r in sorted((r for r in rows if r[2] == seat), key=sort_key):
                lines.append(f"      - name: {q(r[4])}")
                if r[5]:  # no party field for independents
                    lines.append(f"        party: {q(r[5])}")
    with open(path, "w", encoding="utf-8") as f:
        f.write("\n".join(lines) + "\n")


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    cache = os.path.abspath(sys.argv[1])
    if cache.startswith(os.path.dirname(os.path.dirname(OUT_DIR)) + os.sep):
        sys.exit("Use a cache directory outside this repository.")
    for year, build in ((2018, year_2018), (2022, year_2022), (2026, year_2026)):
        rows = build(cache)
        write_yaml(os.path.join(OUT_DIR, f"candidates_{year}.yaml"), year, rows)
        # The CSV has the same candidates in the same order, plus the
        # actual ballot position: a record of what happened.
        rows.sort(key=lambda r: (r[1], r[2], sort_key(r)))
        with open(os.path.join(OUT_DIR, f"candidates_{year}.csv"), "w",
                  newline="", encoding="utf-8") as f:
            w = csv.writer(f)
            w.writerow(FIELDS)
            w.writerows([r[0], r[1], r[2], r[4], r[5], r[3]] for r in rows)
        seats = {r[2] for r in rows}
        print(f"{year}: {len(rows)} candidates in "
              f"{sum(s.endswith('District') for s in seats)} districts and "
              f"{sum(s.endswith('Region') for s in seats)} regions")


if __name__ == "__main__":
    main()
