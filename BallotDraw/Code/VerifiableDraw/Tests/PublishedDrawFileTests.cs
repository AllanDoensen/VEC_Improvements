using System.Text;

namespace VerifiableDraw.Tests;

// Tests for the published draw file: it is made exactly as in the user
// guide's example, and nothing but the program's exact form is accepted.
public class PublishedDrawFileTests
{
    static string Example => File.ReadAllText(TestFiles.Nepean(".draw.yaml"));

    static DrawPlan NepeanPlan()
    {
        var r = DrawRequest.Read(File.ReadAllBytes(TestFiles.Nepean(".request.yaml")));
        Assert.True(r.Ok, string.Join("\n", r.Problems));
        return r.Plan;
    }

    [Fact]
    public void The_Nepean_request_gives_the_example_file_byte_for_byte()
    {
        Assert.Equal(Example, PublishedDrawFile.Write(NepeanPlan(), TestFiles.ExampleVersion));
    }

    [Fact]
    public void The_example_fingerprint_file_is_right()
    {
        // As in guide 04, and as sha256sum -c reads it.
        Assert.Equal("f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc  nepean-2026.draw.yaml\n",
            File.ReadAllText(TestFiles.Nepean(".draw.yaml.sha256")));
        Assert.Equal("f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc",
            Draw.Sha256Hex(File.ReadAllBytes(TestFiles.Nepean(".draw.yaml"))));
    }

    [Fact]
    public void The_example_is_read_back_exactly()
    {
        var p = PublishedDrawFile.Read(Encoding.UTF8.GetBytes(Example));
        Assert.Equal(TestFiles.ExampleVersion, p.Version);
        Assert.Equal("f2d84a320e38552c057aa422d9911f9fe64f312a5b93b63ffaaae93abf4c3afc", p.Fingerprint);
        Assert.Equal(PublishedDrawFile.Write(NepeanPlan(), "v"), PublishedDrawFile.Write(p.Plan, "v"));
        Assert.Equal(DateTimeOffset.Parse("2026-04-10T03:00:00Z"), p.Plan.Sources[0].Time);
    }

    [Fact]
    public void A_note_is_written_after_the_draw_seed()
    {
        var plan = new DrawPlan("E", "P", NepeanPlan().Sources,
            new() { new PlannedDraw("Narracan District", "A note.", new() { "A", "B" }) });
        string text = PublishedDrawFile.Write(plan, "v");
        Assert.Contains("  \"Narracan District\":\n"
            + "    draw_seed: \"bd0076509858ec0a5e6d6ae943330e61a0de9d9538727ff28451881fb037f643\"\n"
            + "    note: \"A note.\"\n    entries:\n      - \"A\"\n      - \"B\"\n", text);
        Assert.Equal("A note.", PublishedDrawFile.Read(Encoding.UTF8.GetBytes(text)).Plan.Draws[0].Note);
    }

    static string Fails(string text) =>
        Assert.Throws<FileProblemException>(() => PublishedDrawFile.Read(Encoding.UTF8.GetBytes(text))).Message;

    [Theory]
    [InlineData("\"HEALY, Sianan (The Greens)\"", "\"HEALY, Sianan (The Greens) \"", "isn't tidy")]
    [InlineData("\"HEALY, Sianan (The Greens)\"", "\"HEALY,  Sianan (The Greens)\"", "isn't tidy")]
    [InlineData("\"HEALY, Sianan (The Greens)\"", "\"angelico, peter (libertarian)\"", "have the same sort key")]
    [InlineData("\"HEALY, Sianan (The Greens)\"", "\"ZZZ\"", "differ from line")]       // out of order
    [InlineData("\"HEALY, Sianan (The Greens)\"", "HEALY, Sianan (The Greens)", "differ from line")]  // not quoted
    [InlineData("draw_seed: \"a37d", "draw_seed: \"b37d", "has been changed")]
    [InlineData("\"Nepean District\":", "\"Nepean district\":", "has been changed")]
    [InlineData("window_minutes: 15", "window_minutes: 0", "from 1 to 1440")]
    [InlineData("    window_minutes: 15\n", "", "no \"window_minutes\"")]
    [InlineData("13:00:00+10:00\"\n  - source: \"ethereum\"", "03:00:00Z\"\n  - source: \"ethereum\"", "differ from line")]
    [InlineData("source: \"drand\"", "source: \"random_org\"", "unknown seed source")]
    [InlineData("source: \"ethereum\"", "source: \"drand\"", "names the drand seed source twice")]
    [InlineData("method: \"VerifiableDraw v3\"", "method: \"VerifiableDraw v2\"", "made by the method \"VerifiableDraw v2\"")]
    [InlineData("# Published draw file", "# A published draw file", "differ from line 1")]
    [InlineData("height: 944417", "height: lots", "isn't a number")]
    public void Anything_but_the_exact_form_is_refused(string replace, string with, string message)
    {
        Assert.Contains(replace, Example);
        Assert.Contains(message, Fails(Example.Replace(replace, with)));
    }

    [Fact]
    public void Line_endings_a_byte_order_mark_and_other_files_are_refused()
    {
        Assert.Contains("Windows line endings", Fails(Example.Replace("\n", "\r\n")));
        Assert.Contains("byte order mark", Fails("\uFEFF" + Example));
        Assert.Contains("isn't a published draw file", Fails("- a list\n"));
        Assert.Contains("no \"method\"", Fails("election: x\n"));
        Assert.Contains("isn't UTF-8", Assert.Throws<FileProblemException>(() => PublishedDrawFile.Read(new byte[] { 0xff })).Message);
    }

    [Fact]
    public void A_file_with_no_draws_or_entries_is_refused()
    {
        int draws = Example.IndexOf("draws:\n", StringComparison.Ordinal);
        Assert.Contains("isn't a section", Fails(Example[..draws] + "draws: []\n"));
        int entries = Example.IndexOf("    entries:\n", StringComparison.Ordinal);
        Assert.Contains("isn't a list", Fails(Example[..entries] + "    entries: \"\"\n"));
    }
}
