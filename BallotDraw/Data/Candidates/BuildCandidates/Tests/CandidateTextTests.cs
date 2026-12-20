namespace BuildCandidates.Tests;

public class CandidateTextTests
{
    // ------------------------------------------------- matching names

    [Theory]
    [InlineData("SIRNINGER RANKIN, Nadia", "Nadia Sirninger Rankin")]
    [InlineData("SMITH, John", "John  Smith")]
    [InlineData("McLEAN, Laura", "Laura McLean")]
    public void Same_name_is_an_exact_match(string listed, string full)
    {
        Assert.Equal("exact", CandidateText.SamePerson(listed, full));
    }

    // Real cases from the VEC's 2022 spreadsheet, which has a few
    // cut-short or misspelt surnames.
    [Theory]
    [InlineData("McLEAN, Laura", "Laura Mclea")]
    [InlineData("CHRISTOE, Ian", "Ian Christo")]
    public void Cut_short_surname_is_a_close_match(string listed, string full)
    {
        Assert.Equal("close", CandidateText.SamePerson(listed, full));
    }

    [Theory]
    [InlineData("SMITH, John", "Jane Brown")]
    [InlineData("SMITH, John", "Jane Smithers")]
    [InlineData("SMITH, John", "John Brown")]
    public void Different_person_is_no_match(string listed, string full)
    {
        Assert.Null(CandidateText.SamePerson(listed, full));
    }

    // -------------------------------------------------------------- CSV

    [Theory]
    [InlineData("Albert Park District", "Albert Park District")]
    [InlineData("", "")]
    [InlineData("SMITH, John", "\"SMITH, John\"")]
    [InlineData("The \"Best\" Party", "\"The \"\"Best\"\" Party\"")]
    [InlineData("two\nlines", "\"two\nlines\"")]
    public void Csv_fields_are_quoted_only_when_needed(string given, string expected)
    {
        Assert.Equal(expected, CandidateText.CsvField(given));
    }

    [Fact]
    public void Csv_reads_back_what_was_written()
    {
        var fields = new[] { "2026", "SMITH, John", "The \"Best\" Party", "", "two\nlines" };
        var text = string.Join(",", fields.Select(CandidateText.CsvField)) + "\r\n" + "a,b\n" + "c";
        var rows = CandidateText.ReadCsv(text);
        Assert.Equal(3, rows.Count);
        Assert.Equal(fields, rows[0]);
        Assert.Equal(new[] { "a", "b" }, rows[1]);
        Assert.Equal(new[] { "c" }, rows[2]);
        Assert.Throws<InvalidDataException>(() => CandidateText.ReadCsv("\"open"));
    }

    // ---------------------------------------------------- draw requests

    [Fact]
    public void Entries_are_written_as_the_style_guide_suggests()
    {
        Assert.Equal("TAYLOR, Nina (Australian Labor Party - Victorian Branch)",
            CandidateText.Entry(new CandidateText.Person("TAYLOR, Nina", "Australian Labor Party - Victorian Branch")));
        Assert.Equal("KING, Adrian William", CandidateText.Entry(new CandidateText.Person("KING, Adrian William", null)));
        Assert.Equal("Animal Justice Party", CandidateText.Entry(new CandidateText.ListedGroup("Animal Justice Party", new() { new("A, B", null) })));
        Assert.Equal("Unnamed group (PITT, Ant; COXALL, Kate)",
            CandidateText.Entry(new CandidateText.ListedGroup(null, new() { new("PITT, Ant", null), new("COXALL, Kate", null) })));
    }

    [Theory]
    [InlineData("SMITH, John (Liberal)", "SMITH, John (Liberal)")]
    [InlineData("O'BRIEN, John", "O'BRIEN, John")]
    [InlineData("2026 Victorian State Election", "2026 Victorian State Election")]
    [InlineData("de BONO, Ann", "de BONO, Ann")]
    [InlineData("Party: the best", "\"Party: the best\"")]
    [InlineData("Party #1", "\"Party #1\"")]
    [InlineData("Party:", "\"Party:\"")]
    [InlineData("(Party)", "\"(Party)\"")]
    [InlineData("-dash", "\"-dash\"")]
    [InlineData("'quoted'", "\"'quoted'\"")]
    [InlineData("say \"hi\"", "say \"hi\"")]
    public void Request_values_are_quoted_only_when_needed(string given, string expected)
    {
        Assert.Equal(expected, CandidateText.RequestValue(given));
    }

    // Every value, plain or quoted, reads back unchanged in a draw request.
    [Theory]
    [InlineData("Party: the best")]
    [InlineData("Party #1")]
    [InlineData("(Party)")]
    [InlineData("-dash")]
    [InlineData("O'BRIEN, John")]
    [InlineData("say \"hi\"")]
    [InlineData("back\\slash")]
    public void Request_values_read_back_unchanged(string entry)
    {
        var text = "election: E\nprepared_from: P\nseed:\n  bitcoin: 1\ndraws:\n  D:\n    - "
            + CandidateText.RequestValue(entry) + "\n";
        var request = VerifiableDraw.DrawRequest.Read(System.Text.Encoding.UTF8.GetBytes(text));
        Assert.True(request.Ok, string.Join("; ", request.Problems));
        Assert.Equal(entry, Assert.Single(Assert.Single(request.Plan.Draws).Entries));
    }

    // ---------------------------------------------------- the data files

    static string DataFile(string name)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            var path = Path.Combine(d.FullName, "BallotDraw", "Data", "Candidates", name);
            if (File.Exists(path))
                return path;
        }
        throw new FileNotFoundException(name);
    }

    static string RepoFile(params string[] parts)
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
        {
            var path = Path.Combine(new[] { d.FullName }.Concat(parts).ToArray());
            if (File.Exists(path))
                return path;
        }
        throw new FileNotFoundException(Path.Combine(parts));
    }

    // Each year's draw request passes the draw program's checks, with a draw
    // for every district and region part, and an entry for every district
    // candidate, group and ungrouped candidate in the CSV.
    [Theory]
    [InlineData(2018, 887)]
    [InlineData(2022, 1196)]
    [InlineData(2026, 1037)]
    public void The_draw_requests_are_ready_to_publish(int year, int candidates)
    {
        var request = VerifiableDraw.DrawRequest.Read(File.ReadAllBytes(DataFile($"candidates_{year}.request.yaml")));
        Assert.True(request.Ok, string.Join("\n", request.Problems));
        var csv = CandidateText.ReadCsv(File.ReadAllText(DataFile($"candidates_{year}.csv"))).Skip(1).ToList();
        Assert.Equal(candidates, csv.Count);
        var draws = request.Plan.Draws;
        Assert.Equal(88, draws.Count(d => d.Name.EndsWith(" District")));
        Assert.Equal(8, draws.Count(d => d.Name.EndsWith(" Region, groups")));
        var regions = csv.Where(f => f[1] == "Council").ToList();
        Assert.Equal(regions.Where(f => f[5] == "").Select(f => f[2]).Distinct().Count(),
            draws.Count(d => d.Name.EndsWith(" Region, ungrouped candidates")));
        int expected = csv.Count(f => f[5] == "") + regions.Where(f => f[5] != "").Select(f => (f[2], f[5])).Distinct().Count();
        Assert.Equal(expected, request.Plan.EntryCount);
    }

    // The style guide's full examples are these files, less the line that
    // says they were made by BuildCandidates.
    [Theory]
    [InlineData(2022, "A.2")]
    [InlineData(2026, "B.2")]
    public void The_style_guide_examples_are_the_data_files(int year, string section)
    {
        var guide = File.ReadAllText(RepoFile("BallotDraw", "UserDoc", "03-Style-guide.md")).Replace("\r\n", "\n");
        var after = guide[guide.IndexOf($"### {section} ")..];
        var start = after.IndexOf("```yaml\n") + "```yaml\n".Length;
        var example = after[start..after.IndexOf("```\n", start)];
        var lines = File.ReadAllText(DataFile($"candidates_{year}.request.yaml")).Split('\n').ToList();
        Assert.StartsWith("# Made by BuildCandidates", lines[2]);
        lines.RemoveAt(2);
        Assert.Equal(string.Join("\n", lines), example);
    }

    // The CSV files list each electorate's candidates in this order.
    [Theory]
    [InlineData(2018)]
    [InlineData(2022)]
    [InlineData(2026)]
    public void The_csv_files_are_in_order(int year)
    {
        var csv = CandidateText.ReadCsv(File.ReadAllText(DataFile($"candidates_{year}.csv"))).Skip(1).ToList();
        var seats = csv.Select(f => f[2]).Distinct().ToList();
        Assert.Equal(96, seats.Count);
        foreach (var seat in seats)
        {
            var people = csv.Where(f => f[2] == seat).Select(f => new CandidateText.Person(f[3], f[4] == "" ? null : f[4])).ToList();
            for (int i = 1; i < people.Count; i++)
                Assert.True(CandidateText.ComparePeople(people[i - 1], people[i]) < 0, $"{year} {seat}: candidate {i + 1} is out of order");
        }
    }

    [Fact]
    public void Case_accents_and_party_decide_the_order_of_people()
    {
        Assert.True(CandidateText.ComparePeople(new("de BONO, Ann", null), new("DOLAN, Bo", null)) < 0);
        Assert.True(CandidateText.ComparePeople(new("SMITH, John", null), new("SMITH, John", "Liberal")) < 0);
        Assert.True(CandidateText.CompareGroups(new("Zed", new()), new(null, new() { new("AARON, A", null) })) < 0);
    }
}
