namespace VerifiableDraw.Tests;

public class CliTests
{
    static (int Exit, string Output, string Errors) Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        int exit = Cli.Run(args, output, errors, "test");
        return (exit, output.ToString(), errors.ToString());
    }

    static string Input => Path.Combine(TestFiles.TestData, "input", "candidates_2018_Altona.yaml");
    const string InputSha256 = "cb2de687ea759f4ad285edc8369d6b8b883d8f1f5f69b3401b56c340596c730b";

    static string BadFile()
    {
        return TestFiles.TempFile("asembly:\n  \"A District\":\n    candidates:\n      - name: \"X\"\n");
    }

    [Theory]
    [InlineData()]
    [InlineData("help")]
    [InlineData("check")]
    [InlineData("draw")]
    [InlineData("draw", "a.yaml", "b.yaml", "c.yaml")]
    public void Bad_commands_show_the_usage(params string[] args)
    {
        var (exit, output, errors) = Run(args);
        Assert.Equal(1, exit);
        Assert.Contains("Usage:", output + errors);
    }

    [Fact]
    public void Check_passes_a_good_file_and_prints_its_sha256()
    {
        var (exit, output, _) = Run("check", Input);
        Assert.Equal(0, exit);
        Assert.Contains("Assembly: 1 district, 5 candidates", output);
        Assert.Contains($"SHA-256: {InputSha256}", output);
        Assert.Contains("Ready to draw", output);
    }

    [Fact]
    public void Check_fails_a_bad_file_and_says_where()
    {
        var path = BadFile();
        try
        {
            var (exit, output, _) = Run("check", path);
            Assert.Equal(1, exit);
            Assert.Contains($"{path}:1:1: error: Unknown key \"asembly\"", output);
            Assert.DoesNotContain("SHA-256", output);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Check_reports_a_missing_file()
    {
        var (exit, output, _) = Run("check", "/no/such/file.yaml");
        Assert.Equal(1, exit);
        Assert.Contains("Can't read the input file", output);
    }

    [Fact]
    public void Draw_prints_the_result()
    {
        var (exit, output, errors) = Run("draw", Input, "--seed", TestFiles.TestSeedHex);
        Assert.Equal(0, exit);
        Assert.Equal("", errors);
        var expected = File.ReadAllText(Path.Combine(TestFiles.TestData, "expected", "candidates_2018_Altona.result.yaml"));
        Assert.Equal(expected.Replace("version: \"" + Version(expected) + "\"", "version: \"test\""), output);
    }

    [Fact]
    public void Draw_writes_the_result_to_a_file()
    {
        var outPath = Path.Combine(Path.GetTempPath(), $"verifiabledraw-test-{Guid.NewGuid():N}.yaml");
        try
        {
            var (exit, _, _) = Run("draw", Input, "--seed", TestFiles.TestSeedHex, outPath, "--input-sha256", InputSha256);
            Assert.Equal(0, exit);
            Assert.Contains("\"Altona District\"", File.ReadAllText(outPath));
        }
        finally { File.Delete(outPath); }
    }

    [Fact]
    public void Draw_accepts_the_published_sha256_in_capitals_and_anywhere()
    {
        var (exit, _, _) = Run("draw", "--input-sha256", InputSha256.ToUpperInvariant(), Input, "--seed", TestFiles.TestSeedHex);
        Assert.Equal(0, exit);
    }

    [Fact]
    public void Draw_refuses_a_file_that_is_not_the_published_one()
    {
        var other = new string('0', 64);
        var (exit, output, errors) = Run("draw", Input, "--seed", TestFiles.TestSeedHex, "--input-sha256", other);
        Assert.Equal(1, exit);
        Assert.Equal("", output);
        Assert.Contains("This isn't the published file", errors);
    }

    [Theory]
    [InlineData("--input-sha256")]
    [InlineData("--input-sha256", "abc")]
    [InlineData("--seed", "abc")]
    public void Draw_rejects_bad_options(params string[] options)
    {
        var (exit, output, _) = Run(new[] { "draw", Input, "--seed", TestFiles.TestSeedHex }.Concat(options).ToArray());
        Assert.Equal(1, exit);
        Assert.Equal("", output);
    }

    [Fact]
    public void Draw_refuses_a_bad_file()
    {
        var path = BadFile();
        try
        {
            var (exit, output, errors) = Run("draw", path, "--seed", TestFiles.TestSeedHex);
            Assert.Equal(1, exit);
            Assert.Equal("", output);
            Assert.Contains("Unknown key \"asembly\"", errors);
            Assert.Contains("Can't draw", errors);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("xyz")]
    [InlineData("00")]                               // short seeds could be guessed
    [InlineData(TestFiles.TestSeedHex + "00")]       // one byte too long
    public void Draw_rejects_a_bad_seed(string seed)
    {
        var (exit, output, errors) = Run("draw", Input, "--seed", seed);
        Assert.Equal(1, exit);
        Assert.Equal("", output);
        Assert.Contains("64 hexadecimal digits", errors);
    }

    [Fact]
    public void Draw_reports_an_output_file_it_cannot_write()
    {
        var (exit, _, errors) = Run("draw", Input, "--seed", TestFiles.TestSeedHex, "/no/such/folder/out.yaml");
        Assert.Equal(1, exit);
        Assert.Contains("Can't write the output file", errors);
    }

    static string Version(string result) =>
        result.Split('\n').First(l => l.StartsWith("  version: ")).Split('"')[1];
}
