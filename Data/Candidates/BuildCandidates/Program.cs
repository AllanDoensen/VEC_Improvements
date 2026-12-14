// Builds the candidate lists in Data/Candidates from the VEC's published data.
//
// Usage:
//     dotnet run --project Data/Candidates/BuildCandidates -- CACHE_DIR
//
// CACHE_DIR is a working folder for the downloaded VEC files. It must be
// outside this repository: the VEC's 2026 candidate file includes contact
// details (phone numbers, email addresses), which must not be committed.
// This program reads only the electorate, candidate name and party from it.
//
// Writes candidates_YEAR.yaml and candidates_YEAR.csv for each year into
// Data/Candidates. See ../ReadMe.md.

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

var sources = new Dictionary<int, string>
{
    [2018] = "VEC archived 2018 results pages, one per district and region (first preference tables)",
    [2022] = "VEC 2022 results pages, one per district and region (first preference tables); "
           + "order checked against the VEC's 2022 district results spreadsheet",
    [2026] = "VEC candidate information spreadsheet, 9 November 2026, 7:58 pm (after the ballot draw)",
};
var notes = new Dictionary<(int, string), string>
{
    [(2022, "Narracan District")] = "The 2022 election failed after a candidate died. "
        + "These are the candidates at the supplementary election on 28 January 2023.",
};

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: dotnet run --project Data/Candidates/BuildCandidates -- CACHE_DIR");
    return 1;
}

// The data files go in Data/Candidates, the folder above this project.
var projectDir = FindUp(AppContext.BaseDirectory, d => File.Exists(Path.Combine(d, "BuildCandidates.csproj")))
    ?? throw new InvalidOperationException("Can't find the BuildCandidates project folder.");
var outDir = Path.GetDirectoryName(projectDir)!;
var repoDir = FindUp(outDir, d => Directory.Exists(Path.Combine(d, ".git")) || File.Exists(Path.Combine(d, ".git")));

var cache = Path.GetFullPath(args[0]);
if (repoDir != null && (cache + Path.DirectorySeparatorChar).StartsWith(repoDir + Path.DirectorySeparatorChar))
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
        var rows = build();
        WriteYaml(Path.Combine(outDir, $"candidates_{year}.yaml"), year, rows);
        WriteCsv(Path.Combine(outDir, $"candidates_{year}.csv"), rows);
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

static void AddSeat(List<Row> rows, int year, string electorate, List<(string Name, string Party)> candidates)
{
    int pos = 0;
    foreach (var (name, party) in candidates)
        rows.Add(new Row(year, HouseOf(electorate), electorate, ++pos, name, party));
}

// The draw program's view of a candidate: no party is null, not "".
static Candidate AsCandidate(Row r) => new Candidate(r.Name, r.Party == "" ? null : r.Party);

static string HouseOf(string electorate) => electorate.EndsWith("District") ? "Assembly" : "Council";

// ------------------------------------------------------------------ output

void WriteYaml(string path, int year, List<Row> rows)
{
    var lines = new List<string>
    {
        $"# Candidates at the {year} Victorian state election.",
        "# Input for a ballot draw: within each seat, candidates are in",
        "# alphabetical order. The actual ballot order is in the CSV file.",
        "# party is left out for independents and candidates with no party.",
        "# Built by BuildCandidates: edit that, not this file.",
        $"year: {year}",
        $"source: {CandidateText.YamlQuote(sources[year])}",
    };
    foreach (var (house, key) in new[] { ("Assembly", "assembly"), ("Council", "council") })
    {
        lines.Add($"{key}:");
        var seats = rows.Where(r => r.House == house).Select(r => r.Electorate).Distinct().Order(StringComparer.Ordinal);
        foreach (var seat in seats)
        {
            lines.Add($"  {CandidateText.YamlQuote(seat)}:");
            if (notes.TryGetValue((year, seat), out var note))
                lines.Add($"    note: {CandidateText.YamlQuote(note)}");
            lines.Add("    candidates:");
            foreach (var r in rows.Where(r => r.Electorate == seat).OrderBy(AsCandidate, CandidateOrder.Comparer))
            {
                lines.Add($"      - name: {CandidateText.YamlQuote(r.Name)}");
                if (r.Party != "") // no party field for independents
                    lines.Add($"        party: {CandidateText.YamlQuote(r.Party)}");
            }
        }
    }
    var bytes = new UTF8Encoding(false).GetBytes(string.Join("\n", lines) + "\n");

    // The file must pass the draw program's checks, exactly as a draw would run them.
    var check = InputCheck.Run(bytes);
    foreach (var problem in check.Problems)
        Console.WriteLine($"  {Path.GetFileName(path)}:{problem}");
    if (!check.Ok)
        throw new BuildException($"{Path.GetFileName(path)} doesn't pass the draw program's checks.");
    File.WriteAllBytes(path, bytes);
}

// The CSV has the same candidates in the same order as the YAML file, plus
// the actual ballot position: a record of what happened.
static void WriteCsv(string path, List<Row> rows)
{
    var sorted = rows.OrderBy(r => r.House, StringComparer.Ordinal)
        .ThenBy(r => r.Electorate, StringComparer.Ordinal)
        .ThenBy(AsCandidate, CandidateOrder.Comparer);
    var sb = new StringBuilder();
    sb.Append("year,house,electorate,candidate,party,ballot_position\r\n");
    foreach (var r in sorted)
        sb.Append(string.Join(",", new[] { r.Year.ToString(), r.House, r.Electorate, r.Name, r.Party, r.Position.ToString() }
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

record Row(int Year, string House, string Electorate, int Position, string Name, string Party);

class BuildException(string message) : Exception(message);
