// Builds the candidate lists in BallotDraw/Data/Candidates from the VEC's published data.
//
// Usage:
//     dotnet run --project BallotDraw/Data/Candidates/BuildCandidates -- CACHE_DIR
//     dotnet run --project BallotDraw/Data/Candidates/BuildCandidates -- --from-csv
//
// CACHE_DIR is a working folder for the downloaded VEC files. It must be
// outside this repository: the VEC's 2026 candidate file and nominations
// pages include contact details (phone numbers, email addresses), which must
// not be committed. This program reads only the electorate, candidate name,
// party and group from them.
//
// Writes candidates_YEAR.csv (the record) and candidates_YEAR.request.yaml
// (a draw request) for each year into BallotDraw/Data/Candidates. With
// --from-csv, downloads nothing: reads the CSV files already there and
// writes only the draw requests. See ../ReadMe.md.

using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using ExcelDataReader;
using VerifiableDraw;

const string Vec = "https://www.vec.vic.gov.au";
const string Blob2018 = "https://itsitecoreblobvecprd01.blob.core.windows.net/public-files/historical-results/state2018";
const string Results2022 = Vec + "/results/state-election-results/2022-state-election-results";
const string Narracan2022 = Vec + "/results/state-election-results/state-by-elections-timeline/narracan-district-supplementary-election-results";
const string File2022Districts = Vec + "/-/media/c4665365795d431e811d0ce818e373d4.xlsx";
const string File2026Candidates = Vec + "/-/media/f487c2abe7274ed4b5bb60daa2b001ad.xls";

// What each year's draw request says about itself. No verifiable draw was
// held, so the seed sources are illustrative, at 4 pm on the day nominations
// closed, the afternoon the VEC held its ballot draws. 2018 and 2022 use only
// a public manual draw: the internet sources the program checks either
// didn't exist yet (Ethereum's RANDAO value began with the Merge in September
// 2022, drand's quicknet chain in August 2023) or can no longer be checked
// as they were then (NIST's 2018 pulses are in an older form, its 2022
// certificate chains to a retired root, and 2018 Bitcoin blocks fall below
// the program's proof-of-work floor). 2026 uses the internet sources; its
// Bitcoin block is the first mined after that time. See ../ReadMe.md.
const string ManualForm = "10 balls drawn from a barrel of 40, numbered 1 to 40, in the order drawn";
var requests = new Dictionary<int, (string PreparedFrom, string[] Seed)>
{
    [2018] = ("VEC archived 2018 results pages (first preference tables); groups from each region's votes received spreadsheet",
              ["manual: 2018-11-09 16:00", "manual_form: " + ManualForm]),
    [2022] = ("VEC 2022 results pages (first preference tables), checked against the VEC's 2022 district results spreadsheet; "
              + "groups from each region's votes received spreadsheet",
              ["manual: 2022-11-11 16:00", "manual_form: " + ManualForm]),
    [2026] = ("VEC candidate information spreadsheet, 9 November 2026; groups from each region's nominations page",
              ["nist: 2026-11-09 16:00", "drand: 2026-11-09 16:00", "ethereum: 2026-11-09 16:00", "bitcoin: 975134"]),
};
// Each 2018 and 2022 region's votes received spreadsheet, once downloaded.
var groupSources = new Dictionary<(int, string), string>();
var notes = new Dictionary<(int, string), string>
{
    [(2022, "Narracan District")] = "The 2022 election failed after a candidate died. "
        + "These are the candidates at the supplementary election on 28 January 2023.",
};

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project BallotDraw/Data/Candidates/BuildCandidates -- CACHE_DIR");
    Console.Error.WriteLine("       dotnet run --project BallotDraw/Data/Candidates/BuildCandidates -- --from-csv");
    return 1;
}
bool fromCsv = args[0] == "--from-csv";

// The data files go in BallotDraw/Data/Candidates, the folder above this project.
var projectDir = FindUp(AppContext.BaseDirectory, d => File.Exists(Path.Combine(d, "BuildCandidates.csproj")))
    ?? throw new InvalidOperationException("Can't find the BuildCandidates project folder.");
var outDir = Path.GetDirectoryName(projectDir)!;
var repoDir = FindUp(outDir, d => Directory.Exists(Path.Combine(d, ".git")) || File.Exists(Path.Combine(d, ".git")));

var cache = fromCsv ? "" : Path.GetFullPath(args[0]);
if (!fromCsv && repoDir != null && (cache + Path.DirectorySeparatorChar).StartsWith(repoDir + Path.DirectorySeparatorChar))
{
    Console.Error.WriteLine("Use a cache directory outside this repository.");
    return 1;
}

// .xls files use old Windows code pages.
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");

try
{
    foreach (var (year, build) in new (int, Func<List<Row>>)[] { (2018, Year2018), (2022, Year2022), (2026, Year2026) })
    {
        var csv = Path.Combine(outDir, $"candidates_{year}.csv");
        List<Row> rows;
        if (fromCsv)
            rows = ReadCsv(csv, year);
        else
        {
            rows = AddGroups(year, build());
            WriteCsv(csv, rows);
        }
        WriteRequest(Path.Combine(outDir, $"candidates_{year}.request.yaml"), year, rows);
        var seats = rows.Select(r => r.Electorate).Distinct().ToList();
        Console.WriteLine($"{year}: {rows.Count} candidates in "
            + $"{seats.Count(s => s.EndsWith("District"))} districts and "
            + $"{seats.Count(s => s.EndsWith("Region"))} regions");
    }
}
catch (Exception e) when (e is BuildException or InvalidDataException or IOException or HttpRequestException)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}
return 0;

// ---------------------------------------------------------------- download

// Downloads url to path, unless it's already there.
string Fetch(string url, string path)
{
    if (File.Exists(path))
        return path;
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    var bytes = http.GetByteArrayAsync(url).GetAwaiter().GetResult();
    File.WriteAllBytes(path, bytes);
    Thread.Sleep(300); // be gentle with the VEC's servers
    return path;
}

string ReadText(string path) => File.ReadAllText(path, new UTF8Encoding(false, false));

// ------------------------------------------------------------- each year

List<Row> Year2018()
{
    var summary = ReadText(Fetch(Blob2018 + "/summary.html", $"{cache}/2018/summary.html"));
    var pages = Regex.Matches(summary, "href=\"([a-z-]+(?:district|region)\\.html)\"")
        .Select(m => m.Groups[1].Value).Distinct().Order(StringComparer.Ordinal);
    var rows = new List<Row>();
    foreach (var name in pages)
    {
        var page = ReadText(Fetch($"{Blob2018}/{name}", $"{cache}/2018/{name}"));
        var electorate = Html.PageTitle(page, @"\s*$");
        AddSeat(rows, 2018, electorate, Html.FirstPreferenceRows(page));
        if (electorate.EndsWith(" Region"))
        {
            var file = Regex.Match(page, "href=\"(files/[a-z-]+votesreceived\\.xls)\"").Groups[1].Value;
            if (file == "")
                throw new BuildException($"2018: no votes received spreadsheet linked from {name}");
            groupSources[(2018, electorate)] = Fetch($"{Blob2018}/{file}", $"{cache}/2018/{file}");
        }
    }
    return rows;
}

List<Row> Year2022()
{
    // The VEC's 2022 results page links to every district and region page.
    var index = ReadText(Fetch(Vec + "/se22", $"{cache}/2022/index.html"));
    var links = Regex.Matches(index,
            "href=\"/results/state-election-results/2022-state-election-results/"
            + "results-by-(?:district|region)/([a-z-]+-(?:district|region)-results)\"")
        .Select(m => m.Groups[1].Value).Distinct().Order(StringComparer.Ordinal);
    var urls = new List<(string Url, string Slug)>();
    foreach (var slug in links)
    {
        var kind = slug.EndsWith("-district-results") ? "district" : "region";
        urls.Add(($"{Results2022}/results-by-{kind}/{slug}", slug));
    }
    // Narracan's 2022 election failed and was held as a supplementary
    // election on 28 January 2023, so its results are on a separate page.
    urls.Add((Narracan2022, "narracan-district-supplementary-election-results"));

    var rows = new List<Row>();
    foreach (var (url, slug) in urls)
    {
        var page = ReadText(Fetch(url, $"{cache}/2022/{slug}.html"));
        var electorate = Html.PageTitle(page, @"\s*(supplementary election )?results$");
        AddSeat(rows, 2022, electorate, Html.FirstPreferenceRows(page));
        if (electorate.EndsWith(" Region"))
        {
            var file = Regex.Match(page, "href=\"(https://[^\"]+-Votes Received\\.xls)\"").Groups[1].Value;
            if (file == "")
                throw new BuildException($"2022: no votes received spreadsheet linked from {slug}");
            groupSources[(2022, electorate)] = Fetch(file.Replace(" ", "%20"), $"{cache}/2022/{slug}-votes-received.xls");
        }
    }
    Check2022BallotOrder(rows);
    return rows;
}

// Checks page order against the "Ballot order" column of the VEC's 2022
// district results spreadsheet, which has it for 87 districts.
void Check2022BallotOrder(List<Row> rows)
{
    var path = Fetch(File2022Districts, $"{cache}/2022/district-results.xlsx");
    var official = new Dictionary<string, Dictionary<int, string>>();
    using (var stream = File.OpenRead(path))
    using (var reader = ExcelReaderFactory.CreateReader(stream))
    {
        reader.Read(); // skip the header row
        while (reader.Read())
        {
            // Column A: district; E: candidate name; F: ballot order (900+ means informal etc.)
            var district = reader.GetValue(0) as string;
            if (string.IsNullOrEmpty(district) || reader.GetValue(5) is not double pos
                || pos != Math.Floor(pos) || pos >= 900)
                continue;
            var seat = district + " District";
            if (!official.ContainsKey(seat))
                official[seat] = new Dictionary<int, string>();
            official[seat][(int)pos] = Convert.ToString(reader.GetValue(4), CultureInfo.InvariantCulture) ?? "";
        }
    }

    int checkedCount = 0;
    foreach (var (electorate, order) in official)
    {
        var listed = rows.Where(r => r.Electorate == electorate).ToList();
        if (listed.Count != order.Count)
            throw new BuildException($"2022 candidate count mismatch: {electorate}");
        foreach (var (pos, name) in order)
        {
            var match = CandidateText.SamePerson(listed[pos - 1].Name, name);
            if (match == null)
                throw new BuildException($"2022 ballot order mismatch: {electorate} {pos}");
            if (match == "close")
                Console.WriteLine($"  note: {electorate} {pos}: page '{listed[pos - 1].Name}', spreadsheet '{name}'");
        }
        checkedCount++;
    }
    Console.WriteLine($"2022: page order matches the VEC's ballot order in {checkedCount} districts");
}

List<Row> Year2026()
{
    var path = Fetch(File2026Candidates, $"{cache}/2026/candidates.xls");
    var rows = new List<Row>();
    var expected = new Dictionary<string, int>();
    string? electorate = null;
    List<string>? header = null;
    int pos = 0;
    using var stream = File.OpenRead(path);
    using var reader = ExcelReaderFactory.CreateReader(stream);
    while (reader.Read())
    {
        var v = Enumerable.Range(0, reader.FieldCount)
            .Select(i => (Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture) ?? "").Trim())
            .ToList();
        if (v[0].EndsWith(" District") || v[0].EndsWith(" Region"))
        {
            electorate = v[0];
            header = null;
            pos = 0;
        }
        else if (electorate != null && v[0].StartsWith('('))
        {
            // e.g. "(1 vacancy, 7 candidates)"
            expected[electorate] = int.Parse(Regex.Match(v[0], @"(\d+) candidates?").Groups[1].Value);
        }
        else if (electorate != null && v[0] == "Candidates")
        {
            header = v;
        }
        else if (header != null && v[0] != "")
        {
            pos++;
            // Only the name and party are kept. The contact columns are not read.
            var party = v[header.IndexOf("RPP Name")];
            rows.Add(new Row(2026, HouseOf(electorate!), electorate!, pos, v[0], party));
        }
    }
    foreach (var (e, n) in expected)
    {
        int got = rows.Count(r => r.Electorate == e);
        if (got != n)
            throw new BuildException($"2026: {e} has {got} candidates, file says {n}");
    }
    return rows;
}

// ------------------------------------------------------------------ groups

// For each region: its candidates in ballot order, each with its group's
// letter and name, from the VEC's group listing for that year. The listing's
// candidates must be exactly the candidates already read, in the same order;
// it only adds the groups.
List<Row> AddGroups(int year, List<Row> rows)
{
    var result = new List<Row>();
    foreach (var seat in rows.Select(r => r.Electorate).Distinct())
    {
        var inSeat = rows.Where(r => r.Electorate == seat).OrderBy(r => r.Position).ToList();
        if (!seat.EndsWith(" Region"))
        {
            result.AddRange(inSeat);
            continue;
        }
        var listed = year == 2026 ? Nominations2026(seat, inSeat) : VotesReceived(groupSources[(year, seat)]);
        // Ungrouped candidates come after every group.
        if (listed.SkipWhile(l => l.Letter != null).Any(l => l.Letter != null))
            throw new BuildException($"{year}: {seat}: a group comes after an ungrouped candidate.");
        // The grouped candidates must match exactly, in order. The ungrouped
        // ones must be the same people; their order may differ, because the
        // 2018 spreadsheets can list them alphabetically. The results page's
        // order is kept as the ballot order.
        int grouped = listed.Count(l => l.Letter != null);
        var names = listed.Select(l => Same(l.Candidate)).ToList();
        var expected = inSeat.Select(r => Same(r.Name)).ToList();
        if (names.Count != expected.Count || !names.Take(grouped).SequenceEqual(expected.Take(grouped))
            || !names.Skip(grouped).Order().SequenceEqual(expected.Skip(grouped).Order()))
            throw new BuildException($"{year}: {seat}: the group listing's candidates don't match the ballot order.\n"
                + $"  listing: {string.Join("; ", names)}\n  ballot:  {string.Join("; ", expected)}");
        if (!names.SequenceEqual(expected))
            Console.WriteLine($"  {year}: {seat}: the group listing has the ungrouped candidates in a different order "
                + "from the results page. The results page's order is kept.");
        for (int i = 0; i < inSeat.Count; i++)
            result.Add(inSeat[i] with { Group = i < grouped ? listed[i].Letter! : "", GroupName = i < grouped ? listed[i].Name : null });
    }
    return result;
}

// Names compared without regard to case or spacing ("MCINTOSH" and "McINTOSH").
static string Same(string name) => Regex.Replace(name.Trim(), @"\s+", " ").ToUpperInvariant();

// The name above a group's column, or null if it has none. The VEC writes
// "Unnamed-1" and so on on its nominations pages, and "Group J" on some
// results pages, for a group without a name.
static string? GroupName(string name)
{
    name = Regex.Replace(name.Trim(), @"\s+", " ");
    return name == "" || Regex.IsMatch(name, @"^(Unnamed-\d+|Group [A-Z]{1,2})$") ? null : name;
}

// 2018 and 2022: the "votes received" spreadsheet for a region. Its column
// headings, in ballot order, are "Group A\n<name>\n<candidate>" (plus "ATL"
// and "TOTAL" columns) and "Ungrouped\n<candidate>".
static List<(string? Letter, string? Name, string Candidate)> VotesReceived(string path)
{
    using var stream = File.OpenRead(path);
    using var reader = ExcelReaderFactory.CreateReader(stream);
    while (reader.Read())
    {
        var cells = Enumerable.Range(0, reader.FieldCount)
            .Select(i => Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture) ?? "").ToList();
        if (!cells.Any(c => c.StartsWith("Group ") || c.StartsWith("Ungrouped")))
            continue;
        var listed = new List<(string?, string?, string)>();
        foreach (var cell in cells)
        {
            var parts = cell.Split('\n').Select(p => p.Trim()).ToArray();
            var letter = Regex.Match(parts[0], @"^Group ([A-Z]{1,2})$");
            if (letter.Success && parts.Length == 3 && parts[2] is not ("ATL" or "TOTAL" or ""))
                listed.Add((letter.Groups[1].Value, GroupName(parts[1]), parts[2]));
            else if (letter.Success && parts.Length == 2 && parts[1] is not ("ATL" or "TOTAL" or ""))
                listed.Add((letter.Groups[1].Value, null, parts[1]));
            else if (parts[0] == "Ungrouped" && parts.Length == 2 && parts[1] != "")
                listed.Add((null, null, parts[1]));
        }
        return listed;
    }
    throw new BuildException($"No group headings found in {Path.GetFileName(path)}");
}

// 2026: the region's nominations page on the VEC's website. It lists each
// group as "A. <name>" followed by its candidates, then "Ungrouped". It also
// has each candidate's contact details, which aren't read: only lines that
// are exactly one of the region's candidate names are used.
List<(string? Letter, string? Name, string Candidate)> Nominations2026(string seat, List<Row> inSeat)
{
    var slug = seat.ToLowerInvariant().Replace(' ', '-');
    var page = ReadText(Fetch($"{Vec}/electoral-boundaries/state-regions/{slug}/nominations", $"{cache}/2026/{slug}-nominations.html"));
    var candidates = inSeat.ToDictionary(r => Same(r.Name), r => r.Name);
    var listed = new List<(string?, string?, string)>();
    var found = new HashSet<string>();
    string? letter = null, name = null;
    foreach (var line in Html.TextLines(page))
    {
        var heading = Regex.Match(line, @"^([A-Z]{1,2})\. (.+)$");
        if (heading.Success)
            (letter, name) = (heading.Groups[1].Value, GroupName(heading.Groups[2].Value));
        else if (line == "Ungrouped")
            (letter, name) = (null, null);
        else if (candidates.ContainsKey(Same(line)) && found.Add(Same(line)))
            listed.Add((letter, name, line));
    }
    return listed;
}

static void AddSeat(List<Row> rows, int year, string electorate, List<(string Name, string Party)> candidates)
{
    int pos = 0;
    foreach (var (name, party) in candidates)
        rows.Add(new Row(year, HouseOf(electorate), electorate, ++pos, name, party));
}

// A candidate as the lists order them: no party is null, not "".
static CandidateText.Person AsCandidate(Row r) => new(r.Name, r.Party == "" ? null : r.Party);

static string HouseOf(string electorate) => electorate.EndsWith("District") ? "Assembly" : "Council";

// ------------------------------------------------------------------ output

// A draw request for the year, in the style the style guide suggests: one
// draw for each district, then for each region a groups draw and an
// ungrouped candidates draw (each left out if empty). The draw program
// puts draws and entries in its own order, so the order here is only for
// reading: districts and regions alphabetical, and entries in the order of
// the CSV (groups with a name first, then groups without one).
void WriteRequest(string path, int year, List<Row> rows)
{
    var (preparedFrom, seed) = requests[year];
    var lines = new List<string>
    {
        $"# Draw request for the {year} Victorian state election.",
        "# Example only: the seed sources are illustrative.",
        $"# Made by BuildCandidates from candidates_{year}.csv: edit that, not this file.",
        $"election: {CandidateText.RequestValue($"{year} Victorian State Election")}",
        $"prepared_from: {CandidateText.RequestValue(preparedFrom)}",
        "",
        "seed:",
    };
    lines.AddRange(seed.Select(l => "  " + l));
    lines.Add("");
    lines.Add("draws:");

    void AddDraw(string name, IEnumerable<string> entries)
    {
        lines.Add($"  {CandidateText.RequestValue(name)}:");
        var indent = "    ";
        if (notes.TryGetValue((year, name), out var note))
        {
            lines.Add($"    note: {CandidateText.RequestValue(note)}");
            lines.Add("    entries:");
            indent = "      ";
        }
        foreach (var e in entries)
            lines.Add($"{indent}- {CandidateText.RequestValue(e)}");
    }

    foreach (var house in new[] { "Assembly", "Council" })
    {
        var seats = rows.Where(r => r.House == house).Select(r => r.Electorate).Distinct().Order(StringComparer.Ordinal);
        foreach (var seat in seats)
        {
            var inSeat = rows.Where(r => r.Electorate == seat).ToList();
            if (house == "Assembly")
            {
                AddDraw(seat, inSeat.Select(AsCandidate).Order(CandidateText.PersonOrder).Select(CandidateText.Entry));
                continue;
            }
            var groups = inSeat.Where(r => r.Group != "").GroupBy(r => r.Group)
                .Select(g => new CandidateText.ListedGroup(g.First().GroupName, g.OrderBy(r => r.Position).Select(AsCandidate).ToList()))
                .Order(CandidateText.GroupOrder).ToList();
            if (groups.Count > 0)
                AddDraw($"{seat}, groups", groups.Select(CandidateText.Entry));
            // Ungrouped candidates never have a party on the ballot paper.
            var ungrouped = inSeat.Where(r => r.Group == "").Select(AsCandidate).Order(CandidateText.PersonOrder).ToList();
            if (ungrouped.Count > 0)
                AddDraw($"{seat}, ungrouped candidates", ungrouped.Select(c => c.Name));
        }
    }
    var bytes = new UTF8Encoding(false).GetBytes(string.Join("\n", lines) + "\n");

    // The draw program must accept it, with every entry there: one for each
    // district candidate, ungrouped candidate and group.
    var request = DrawRequest.Read(bytes);
    if (!request.Ok)
        throw new BuildException($"{Path.GetFileName(path)}:\n  " + string.Join("\n  ", request.Problems));
    int expected = rows.Count(r => r.Group == "") + rows.Where(r => r.Group != "").Select(r => (r.Electorate, r.Group)).Distinct().Count();
    if (request.Plan.EntryCount != expected)
        throw new BuildException($"{Path.GetFileName(path)}: {request.Plan.EntryCount} entries, expected {expected}.");
    File.WriteAllBytes(path, bytes);
}

// Reads a CSV file written by WriteCsv back into rows.
static List<Row> ReadCsv(string path, int year)
{
    var table = CandidateText.ReadCsv(File.ReadAllText(path, new UTF8Encoding(false, true)));
    const string header = "year,house,electorate,candidate,party,group,group_name,ballot_position";
    if (table.Count == 0 || string.Join(",", table[0]) != header)
        throw new BuildException($"{Path.GetFileName(path)}: the first line isn't \"{header}\".");
    var rows = new List<Row>();
    foreach (var f in table.Skip(1))
    {
        if (f.Count != 8 || f[0] != year.ToString() || !int.TryParse(f[7], out int pos))
            throw new BuildException($"{Path.GetFileName(path)}: bad row: {string.Join(",", f)}");
        rows.Add(new Row(year, f[1], f[2], pos, f[3], f[4], f[5], f[6] == "" ? null : f[6]));
    }
    return rows;
}

// The CSV has every candidate, in alphabetical order in each electorate,
// with the actual ballot position and, in regions, the group letter and name:
// a record of what happened. Every electorate, name, party and group name
// must be tidy text, as the draw program requires of entries.
static void WriteCsv(string path, List<Row> rows)
{
    foreach (var r in rows)
        foreach (var text in new[] { r.Electorate, r.Name, r.Party, r.GroupName })
            if (!string.IsNullOrEmpty(text) && !TextRules.IsTidy(text))
                throw new BuildException($"{Path.GetFileName(path)}: \"{text}\" isn't tidy text.");
    var sorted = rows.OrderBy(r => r.House, StringComparer.Ordinal)
        .ThenBy(r => r.Electorate, StringComparer.Ordinal)
        .ThenBy(AsCandidate, CandidateText.PersonOrder);
    var sb = new StringBuilder();
    sb.Append("year,house,electorate,candidate,party,group,group_name,ballot_position\r\n");
    foreach (var r in sorted)
        sb.Append(string.Join(",", new[] { r.Year.ToString(), r.House, r.Electorate, r.Name, r.Party, r.Group, r.GroupName ?? "", r.Position.ToString() }
            .Select(CandidateText.CsvField))).Append("\r\n");
    File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
}

// ------------------------------------------------------------------ helpers

static string? FindUp(string start, Func<string, bool> test)
{
    for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
        if (test(d.FullName))
            return d.FullName;
    return null;
}

// Group is the group's letter in a region ("" for districts and ungrouped
// candidates), and GroupName the name above its column (null if none).
record Row(int Year, string House, string Electorate, int Position, string Name, string Party,
           string Group = "", string? GroupName = null);

class BuildException(string message) : Exception(message);
