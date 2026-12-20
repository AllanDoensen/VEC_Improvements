namespace VerifiableDraw.Tests;

// Tests for the check, publish and draw commands: exit codes, messages,
// the files they write, and bad arguments and files.
public class CliTests
{
    static (int Exit, string Output, string Errors) Run(params string[] args) =>
        SharedSeedTests.Run(SharedSeedTests.Internet(), () => SharedSeedTests.Later, args);

    [Theory]
    [InlineData()]
    [InlineData("help")]
    [InlineData("check")]
    [InlineData("check", "a.yaml", "b.yaml")]
    [InlineData("publish")]
    [InlineData("publish", "a.yaml", "b.yaml", "c.yaml")]
    [InlineData("draw")]
    [InlineData("draw", "a.yaml", "b.yaml", "c.yaml")]
    [InlineData("draw", "a.yaml", "--seed", "00")]
    [InlineData("seed", "random_org", "x")]
    public void Bad_commands_show_the_usage(params string[] args)
    {
        var (exit, output, errors) = Run(args);
        Assert.Equal(1, exit);
        Assert.Equal("", output);
        Assert.StartsWith("Usage:", errors);
    }

    [Fact]
    public void Check_lists_what_a_good_request_sets_out()
    {
        var (exit, output, errors) = Run("check", TestFiles.Nepean(".request.yaml"));
        Assert.True(exit == 0, output + errors);
        Assert.Contains("Election: 2026 Nepean District By-election\n", output.ReplaceLineEndings("\n"));
        Assert.Contains("Seed: nist at 2026-04-10T13:00:00+10:00 (Melbourne time 2026-04-10 13:00), window 15 minutes", output);
        Assert.Contains("Draws: 1 draw, 8 entries", output);
        Assert.Contains("  Nepean District: 8 entries", output);
        Assert.EndsWith("Ready to publish.\n", output.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void Check_lists_every_problem_with_its_line()
    {
        var path = TestFiles.TempFile("election: E\nprepared_from: P\nseed:\n  bitcoin: lots\ndraws:\n  A:\n    - x\n    - X\n");
        try
        {
            var (exit, output, _) = Run("check", path);
            Assert.Equal(1, exit);
            Assert.Contains($"{path}:4:12: error: bitcoin must be the number of a Bitcoin block", output);
            Assert.Contains($"{path}:8:7: error: \"x\" and \"X\" in the draw \"A\" differ only in capitals or accents", output);
            Assert.Contains("Not ready: 2 errors.", output);
            Assert.DoesNotContain("Ready to publish", output);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Check_reports_a_missing_file()
    {
        var (exit, _, errors) = Run("check", "/no/such/file.yaml");
        Assert.Equal(1, exit);
        Assert.Contains("Can't read the draw request", errors);
    }

    [Fact]
    public void Publish_writes_the_published_draw_file_and_its_fingerprint_file()
    {
        var dir = TestFiles.TempDir();
        try
        {
            string request = Path.Combine(dir, "nepean-2026.request.yaml");
            File.Copy(TestFiles.Nepean(".request.yaml"), request);
            var (exit, output, errors) = Run("publish", request);
            Assert.True(exit == 0, output + errors);
            string published = Path.Combine(dir, "nepean-2026.draw.yaml");
            string text = File.ReadAllText(published);
            Assert.Equal(File.ReadAllText(TestFiles.Nepean(".draw.yaml")).Replace(TestFiles.ExampleVersion, "test"), text);
            string fingerprint = Draw.Sha256Hex(File.ReadAllBytes(published));
            Assert.Equal($"{fingerprint}  nepean-2026.draw.yaml\n", File.ReadAllText(published + ".sha256"));
            Assert.Contains($"Fingerprint: {fingerprint}", output);

            // It never replaces a file that exists.
            (exit, _, errors) = Run("publish", request);
            Assert.Equal(1, exit);
            Assert.Contains("already exists", errors);
            Assert.Equal(text, File.ReadAllText(published));

            // A name can be given.
            (exit, _, _) = Run("publish", request, Path.Combine(dir, "other.yaml"));
            Assert.Equal(0, exit);
            Assert.True(File.Exists(Path.Combine(dir, "other.yaml.sha256")));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Publish_writes_nothing_for_a_request_with_errors()
    {
        var dir = TestFiles.TempDir();
        try
        {
            string request = Path.Combine(dir, "bad.yaml");
            File.WriteAllText(request, "election: E\n");
            var (exit, output, _) = Run("publish", request);
            Assert.Equal(1, exit);
            Assert.Contains("Not ready", output);
            Assert.Equal(new[] { request }, Directory.GetFiles(dir));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("nepean-2026.request.yaml", ".draw.yaml", "nepean-2026.draw.yaml")]
    [InlineData("nepean-2026.yaml", ".draw.yaml", "nepean-2026.draw.yaml")]
    [InlineData("nepean-2026.REQUEST.YAML", ".draw.yaml", "nepean-2026.draw.yaml")]
    [InlineData("request", ".draw.yaml", "request.draw.yaml")]
    [InlineData("nepean-2026.draw.yaml", ".result.yaml", "nepean-2026.result.yaml")]
    [InlineData("nepean-2026.yml", ".result.yaml", "nepean-2026.result.yaml")]
    public void Files_are_named_after_the_file_they_are_made_from(string from, string ending, string expected)
    {
        string fromEnding = ending == ".draw.yaml" ? ".request.yaml" : ".draw.yaml";
        Assert.Equal(Path.Combine("folder", expected), Cli.NameAfter(Path.Combine("folder", from), fromEnding, ending));
    }

    [Fact]
    public void Draw_writes_the_result_and_its_fingerprint_file()
    {
        var dir = TestFiles.TempDir();
        try
        {
            string request = Path.Combine(dir, "test.yaml");
            File.WriteAllText(request, SharedSeedTests.Request(SharedSeedTests.AllSources));
            Assert.Equal(0, Run("publish", request).Exit);
            string published = Path.Combine(dir, "test.draw.yaml");
            string fingerprint = Draw.Sha256Hex(File.ReadAllBytes(published));

            var (exit, output, errors) = Run("draw", published, "--fingerprint", fingerprint.ToUpperInvariant());
            Assert.True(exit == 0, output + errors);
            string result = Path.Combine(dir, "test.result.yaml");
            Assert.Contains($"published_draw_file:\n  name: \"test.draw.yaml\"\n  fingerprint: \"{fingerprint}\"\n", File.ReadAllText(result));
            Assert.Equal($"{Draw.Sha256Hex(File.ReadAllBytes(result))}  test.result.yaml\n", File.ReadAllText(result + ".sha256"));
            Assert.Contains("Drew 2 draws.", output);

            (exit, _, errors) = Run("draw", published);
            Assert.Equal(1, exit);
            Assert.Contains("already exists", errors);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Draw_refuses_a_file_that_is_not_the_published_one()
    {
        var (exit, _, errors) = Run("draw", TestFiles.Nepean(".draw.yaml"), "/no/such/folder/r.yaml", "--fingerprint", new string('a', 64));
        Assert.Equal(1, exit);
        Assert.Contains("This isn't the published file", errors);
    }

    [Fact]
    public void Draw_refuses_a_published_draw_file_that_does_not_hold_up()
    {
        var path = TestFiles.TempFile(File.ReadAllText(TestFiles.Nepean(".draw.yaml")).Replace("\"HUTCHISON, Tracee\"", "\"HUTCHISON,  Tracee\""));
        try
        {
            var (exit, _, errors) = Run("draw", path, path + ".result");
            Assert.Equal(1, exit);
            Assert.Contains("Can't draw: The entry in \"Nepean District\" \"HUTCHISON,  Tracee\" isn't tidy", errors);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Draw_refuses_a_draw_request()
    {
        var (exit, _, errors) = Run("draw", TestFiles.Nepean(".request.yaml"), "/no/such/folder/r.yaml");
        Assert.Equal(1, exit);
        Assert.Contains("Can't draw:", errors);
    }

    [Theory]
    [InlineData("--fingerprint")]
    [InlineData("--fingerprint", "xyz")]
    public void Draw_rejects_bad_options(params string[] options)
    {
        var (exit, _, errors) = Run(new[] { "draw", TestFiles.Nepean(".draw.yaml") }.Concat(options).ToArray());
        Assert.Equal(1, exit);
        Assert.Contains("--fingerprint", errors);
    }

    [Fact]
    public void Draw_reports_a_result_file_it_cannot_write()
    {
        var dir = TestFiles.TempDir();
        try
        {
            string request = Path.Combine(dir, "test.yaml");
            File.WriteAllText(request, SharedSeedTests.Request("  bitcoin: 980062\n"));
            Assert.Equal(0, Run("publish", request).Exit);
            var (exit, _, errors) = Run("draw", Path.Combine(dir, "test.draw.yaml"), "/no/such/folder/r.yaml");
            Assert.Equal(1, exit);
            Assert.Contains("Can't write /no/such/folder/r.yaml", errors);
        }
        finally { Directory.Delete(dir, true); }
    }
}
