using System.Text;

namespace VerifiableDraw.Tests;

// Tests for reading a draw request: what a good request gives, how it is
// tidied and ordered, and every kind of mistake, reported on the right line.
public class DrawRequestTests
{
    const string Good =
        "# A comment, which the program ignores.\n"
        + "election: 2026 Test Election\n"
        + "prepared_from: Test nominations, 1 November 2026\n"
        + "seed:\n"
        + "  ethereum: 2026-11-09 16:00\n"
        + "  bitcoin: 975140\n"
        + "  nist: 2026-04-10 13:00\n"
        + "  drand: \"2026-11-09 16:00\"\n"
        + "draws:\n"
        + "  Zeta District:\n"
        + "    - SMITH, Jane (Liberal)\n"
        + "    - de BONO,   Ann\n"
        + "    - \"(Unnamed) group\"\n"
        + "  alpha district:\n"
        + "    note: A note,  tidied.\n"
        + "    entries:\n"
        + "      - ONLY, One\n"
        + "  Mid District:\n"
        + "    entries:\n"
        + "      - B\n"
        + "      - a\n";

    static DrawRequest Read(string text) => DrawRequest.Read(Encoding.UTF8.GetBytes(text));

    static string Problems(DrawRequest r) => string.Join("\n", r.Problems);

    [Fact]
    public void A_good_request_gives_its_plan_in_the_fixed_order()
    {
        var r = Read(Good);
        Assert.True(r.Ok, Problems(r));
        var plan = r.Plan;
        Assert.Equal("2026 Test Election", plan.Election);
        Assert.Equal("Test nominations, 1 November 2026", plan.PreparedFrom);
        Assert.Equal(new[] { "nist", "bitcoin", "drand", "ethereum" }, plan.Sources.Select(s => s.Type));
        Assert.Equal(new[] { "alpha district", "Mid District", "Zeta District" }, plan.Draws.Select(d => d.Name));
        Assert.Equal(new[] { "(Unnamed) group", "de BONO, Ann", "SMITH, Jane (Liberal)" }, plan.Draws[2].Entries);
        Assert.Equal(new[] { "a", "B" }, plan.Draws[1].Entries);
        Assert.Equal("A note, tidied.", plan.Draws[0].Note);
        Assert.Null(plan.Draws[1].Note);
        Assert.Equal(6, plan.EntryCount);
    }

    [Fact]
    public void Melbourne_times_get_their_offset_for_the_day()
    {
        var plan = Read(Good).Plan;
        // April 2026 is standard time (+10:00); November is daylight saving (+11:00).
        Assert.Equal("2026-04-10T13:00:00+10:00", plan.Sources[0].TimeText);
        Assert.Equal(DateTimeOffset.Parse("2026-04-10T03:00:00Z"), plan.Sources[0].Time);
        Assert.Equal("2026-11-09T16:00:00+11:00", plan.Sources[2].TimeText);
        Assert.Equal("2026-11-09T16:00:00+11:00", plan.Sources[3].TimeText);
    }

    [Fact]
    public void The_nist_window_is_15_minutes_unless_given()
    {
        Assert.Equal(15, Read(Good).Plan.Sources[0].WindowMinutes);
        var r = Read(Good.Replace("  nist: 2026-04-10 13:00\n", "  nist: 2026-04-10 13:00\n  nist_window_minutes: 30\n"));
        Assert.True(r.Ok, Problems(r));
        Assert.Equal(30, r.Plan.Sources[0].WindowMinutes);
        Assert.Equal(975140, r.Plan.Sources[1].Height);
    }

    [Fact]
    public void Windows_line_endings_and_a_byte_order_mark_are_fine()
    {
        var r = Read("\uFEFF" + Good.Replace("\n", "\r\n"));
        Assert.True(r.Ok, Problems(r));
        Assert.Equal(Read(Good).Plan.Draws.Select(d => d.Name), r.Plan.Draws.Select(d => d.Name));
    }

    [Fact]
    public void The_order_the_request_is_written_in_makes_no_difference()
    {
        string reordered = "draws:\n  Mid District:\n    - a\n    - B\n  alpha district:\n    note: A note, tidied.\n"
            + "    entries:\n      - ONLY, One\n  Zeta District:\n    - \"(Unnamed) group\"\n    - SMITH, Jane (Liberal)\n"
            + "    - de BONO, Ann\nseed:\n  drand: 2026-11-09 16:00\n  nist: 2026-04-10 13:00\n  bitcoin: 975140\n"
            + "  ethereum: 2026-11-09 16:00\nprepared_from: Test nominations, 1 November 2026\nelection: 2026 Test Election\n";
        var r = Read(reordered);
        Assert.True(r.Ok, Problems(r));
        Assert.Equal(PublishedDrawFile.Write(Read(Good).Plan, "v"), PublishedDrawFile.Write(r.Plan, "v"));
    }

    // Each case: a change to the good request, the line the error is on, and part of its message.
    [Theory]
    [InlineData("election: 2026 Test Election\n", "", 2, "no election section")]
    [InlineData("election: 2026 Test Election\n", "election:\n", 2, "The election is empty")]
    [InlineData("election: 2026 Test Election\n", "election: 2026 Test Election\nelection: Again\n", 3, "\"election\" is listed twice")]
    [InlineData("election: 2026 Test Election\n", "election: 2026 Test Election\nyear: 2026\n", 3, "Unknown section \"year\"")]
    [InlineData("election: 2026 Test Election\n", "election: \"2026 Test\n  Election\"\n", 2, "must be on one line")]
    [InlineData("election: 2026 Test Election\n", "election: |\n  2026 Test Election\n", 2, "must be on one line")]
    [InlineData("election: 2026 Test Election\n", "election:\n  - 2026\n", 3, "not a list or a section")]
    [InlineData("election: 2026 Test Election\n", "election: \"2026\tTest\"\n", 2, "contains a tab")]
    [InlineData("  nist: 2026-04-10 13:00\n", "  nist: 10/04/2026 1pm\n", 7, "written YYYY-MM-DD HH:MM")]
    [InlineData("  nist: 2026-04-10 13:00\n", "  nist: 2026-04-10T13:00:00+10:00\n", 7, "written YYYY-MM-DD HH:MM")]
    [InlineData("  nist: 2026-04-10 13:00\n", "  nist: 2026-02-30 13:00\n", 7, "written YYYY-MM-DD HH:MM")]
    [InlineData("  nist: 2026-04-10 13:00\n", "  nist: 2026-10-04 02:30\n", 7, "doesn't exist in Melbourne")]
    [InlineData("  nist: 2026-04-10 13:00\n", "  nist: 2026-04-05 02:30\n", 7, "happens twice in Melbourne")]
    [InlineData("  nist: 2026-04-10 13:00\n", "  nist: 2026-04-10 13:00\n  nist_window_minutes: 0\n", 8, "from 1 to 1440")]
    [InlineData("  nist: 2026-04-10 13:00\n", "  nist: 2026-04-10 13:00\n  nist_window_minutes: 15 minutes\n", 8, "from 1 to 1440")]
    [InlineData("  nist: 2026-04-10 13:00\n", "  nist_window_minutes: 15\n", 7, "seed names no nist source")]
    [InlineData("  nist: 2026-04-10 13:00\n", "  nist: 2026-04-10 13:00\n  nist: 2026-04-10 14:00\n", 8, "\"nist\" is listed twice")]
    [InlineData("  nist: 2026-04-10 13:00\n", "  random_org: 2026-04-10 13:00\n", 7, "Unknown seed source \"random_org\"")]
    [InlineData("  bitcoin: 975140\n", "  bitcoin: 975,140\n", 6, "without commas")]
    [InlineData("  bitcoin: 975140\n", "  bitcoin: -5\n", 6, "number of a Bitcoin block")]
    [InlineData("  bitcoin: 975140\n", "  bitcoin: 0\n", 6, "number of a Bitcoin block")]
    [InlineData("seed:\n  ethereum: 2026-11-09 16:00\n  bitcoin: 975140\n  nist: 2026-04-10 13:00\n  drand: \"2026-11-09 16:00\"\n",
                "seed:\n", 4, "at least one seed source")]
    [InlineData("    - SMITH, Jane (Liberal)\n", "    - SMITH, Jane (Liberal)\n    - smith, jane (liberal)\n", 12, "differ only in capitals or accents")]
    [InlineData("    - SMITH, Jane (Liberal)\n", "    - SMITH, Jane (Liberal)\n    - SMITH,  Jane (Liberal)\n", 12, "is listed twice in the draw \"Zeta District\"")]
    [InlineData("    - SMITH, Jane (Liberal)\n", "    - SMITH: Jane\n", 11, "not a list or a section")]
    [InlineData("    - SMITH, Jane (Liberal)\n", "    - (Independent) SMITH\n", 11, "starts with \"(\", so it must be in double quotes")]
    [InlineData("    - SMITH, Jane (Liberal)\n", "    - *SMITH\n", 1, "anchor")]   // YamlDotNet gives no line for this one
    [InlineData("    - SMITH, Jane (Liberal)\n", "    - \"SMITH\\u00a0Jane\"\n", 11, "unusual space character")]
    [InlineData("    - SMITH, Jane (Liberal)\n", "    - - SMITH\n", 11, "not a list or a section")]
    [InlineData("  Zeta District:\n", "  zeta district:\n    - X\n  Zeta District:\n", 12, "differ only in capitals or accents")]
    [InlineData("  Zeta District:\n", "  Mid District:\n", 18, "\"Mid District\" is listed twice")]
    [InlineData("  Zeta District:\n    - SMITH, Jane (Liberal)\n    - de BONO,   Ann\n    - \"(Unnamed) group\"\n",
                "  Zeta District:\n", 10, "has no entries")]
    [InlineData("  Zeta District:\n    - SMITH, Jane (Liberal)\n    - de BONO,   Ann\n    - \"(Unnamed) group\"\n",
                "  Zeta District: SMITH\n", 10, "must be a list")]
    [InlineData("    note: A note,  tidied.\n    entries:\n      - ONLY, One\n", "    note: A note\n", 15, "has no entries: list them under entries:")]
    [InlineData("    note: A note,  tidied.\n", "    note: A note\n    notes: Another\n", 16, "Unknown label \"notes\"")]
    [InlineData("draws:\n", "draws: []\nold:\n", 9, "at least one draw")]
    public void Mistakes_are_reported_on_their_line(string replace, string with, int line, string message)
    {
        Assert.Contains(replace, Good);
        var r = Read(Good.Replace(replace, with));
        Assert.False(r.Ok);
        Assert.Null(r.Plan);
        Assert.True(r.Problems.Any(p => p.Message.Contains(message) && p.Line == line),
            $"Wanted line {line}: {message}\nGot:\n{Problems(r)}");
    }

    [Fact]
    public void Every_problem_is_reported_not_just_the_first()
    {
        var r = Read(Good.Replace("  bitcoin: 975140\n", "  bitcoin: lots\n").Replace("      - B\n", "      - B\n      - b\n"));
        Assert.Equal(2, r.Problems.Count);
        Assert.Equal(new long[] { 6, 21 }, r.Problems.Select(p => p.Line));
    }

    [Theory]
    [InlineData("")]
    [InlineData("# only a comment\n")]
    [InlineData("- a list\n")]
    [InlineData("election: x\n---\nelection: y\n")]
    [InlineData("election: &a x\n")]
    [InlineData("election: !!str x\n")]
    public void Files_that_are_not_draw_requests_are_errors(string text)
    {
        Assert.False(Read(text).Ok);
    }

    [Fact]
    public void A_file_that_is_not_UTF8_is_an_error()
    {
        var r = DrawRequest.Read(new byte[] { 0x65, 0x6c, 0xff, 0x0a });
        Assert.Contains("isn't UTF-8", Problems(r));
    }

    [Fact]
    public void Another_time_zone_can_be_given()
    {
        // The times are converted with the time zone given; normally this
        // computer's own data for Melbourne.
        var r = DrawRequest.Read(Encoding.UTF8.GetBytes(Good), TimeZoneInfo.Utc);
        Assert.True(r.Ok, Problems(r));
        Assert.Equal("2026-04-10T13:00:00+00:00", r.Plan.Sources[0].TimeText);
    }
}
