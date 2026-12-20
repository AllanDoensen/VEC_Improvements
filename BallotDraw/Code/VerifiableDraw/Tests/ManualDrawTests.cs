using System.Security.Cryptography;
using System.Text;
using VerifiableDraw.Sources;

namespace VerifiableDraw.Tests;

// A public manual draw as a seed source: its numbers are typed in with
// --manual. The VEC decides the form of the draw; the program only checks
// that the numbers are whole numbers separated by commas, and writes them
// one way.
public class ManualDrawTests
{
    const string Manual = "  manual: 2026-12-14 10:00\n  manual_form: 3 balls drawn from 40, numbered 1 to 40, in the order drawn\n";

    static (string Published, string Result, string Output) Drawn(string seedLines, string numbers) =>
        SharedSeedTests.PublishAndDraw(seedLines, null, null, "--manual", numbers);

    static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    // ------------------------------------------------- the numbers

    [Theory]
    [InlineData("7, 23, 31", "7,23,31")]
    [InlineData("7,23,31", "7,23,31")]
    [InlineData(" 07 ,  023,31 ", "7,23,31")]
    [InlineData("0", "0")]
    [InlineData("00, 5", "0,5")]
    [InlineData("12345678901234567890", "12345678901234567890")]
    public void Numbers_are_written_one_way(string typed, string written)
    {
        Assert.Equal(written, ManualDraw.Standard(typed, out string problem));
        Assert.Null(problem);
    }

    [Theory]
    [InlineData("")]
    [InlineData("7,,23")]
    [InlineData("7, 23,")]
    [InlineData("7; 23")]
    [InlineData("7 23")]
    [InlineData("-7")]
    [InlineData("1.5")]
    [InlineData("seven")]
    [InlineData("7,\t23")]
    [InlineData("٧")]
    public void Anything_but_whole_numbers_separated_by_commas_is_refused(string typed)
    {
        Assert.Null(ManualDraw.Standard(typed, out string problem));
        Assert.Contains("isn't whole numbers separated by commas", problem);
    }

    // ------------------------------------------------- the draw request

    [Fact]
    public void A_request_names_a_manual_draw_with_its_form()
    {
        var r = DrawRequest.Read(Encoding.UTF8.GetBytes(SharedSeedTests.Request(Manual)));
        Assert.True(r.Ok, string.Join("; ", r.Problems));
        var spec = Assert.Single(r.Plan.Sources);
        Assert.Equal("manual", spec.Type);
        Assert.Equal("2026-12-14T10:00:00+11:00", spec.TimeText);
        Assert.Equal("3 balls drawn from 40, numbered 1 to 40, in the order drawn", spec.Form);
        Assert.Equal("manual draw at 2026-12-14T10:00:00+11:00", spec.Name);
    }

    [Theory]
    [InlineData("  manual: 2026-12-14 10:00\n", 4, "A manual draw needs manual_form")]
    [InlineData("  bitcoin: 980062\n  manual_form: 3 balls\n", 5, "manual_form is for a manual draw")]
    [InlineData("  manual: 14 December 2026\n  manual_form: 3 balls\n", 4, "must be a Melbourne date and time")]
    [InlineData("  manual: 2026-12-14 10:00\n  manual_form: \"\"\n", 5, "manual_form is empty")]
    public void Mistakes_with_a_manual_draw_are_reported(string seedLines, int line, string message)
    {
        var r = DrawRequest.Read(Encoding.UTF8.GetBytes(SharedSeedTests.Request(seedLines)));
        Assert.False(r.Ok);
        Assert.Contains(r.Problems, p => p.Line == line && p.Message.Contains(message));
    }

    [Fact]
    public void Check_lists_the_manual_draw_with_its_form_and_no_timing_warning()
    {
        var path = TestFiles.TempFile(SharedSeedTests.Request(Manual));
        try
        {
            var (exit, output, errors) = SharedSeedTests.Run(SharedSeedTests.Internet(), () => SharedSeedTests.Later, "check", path);
            Assert.True(exit == 0, output + errors);
            Assert.Contains("Seed: manual draw at 2026-12-14T10:00:00+11:00 (Melbourne time 2026-12-14 10:00): "
                + "3 balls drawn from 40, numbered 1 to 40, in the order drawn\n", output.ReplaceLineEndings("\n"));
            Assert.DoesNotContain("Warning", output);
        }
        finally { File.Delete(path); }
    }

    // ------------------------------------------------- drawing

    [Fact]
    public void The_numbers_are_hashed_into_the_seed_and_recorded()
    {
        var (published, result, output) = Drawn(Manual, "07, 23, 31");
        Assert.Contains("  - source: \"manual\"\n    time: \"2026-12-14T10:00:00+11:00\"\n"
            + "    form: \"3 balls drawn from 40, numbered 1 to 40, in the order drawn\"\n", published);
        const string hashed = "VerifiableDraw seed v1\nmanual 2026-12-14T10:00:00+11:00 7,23,31";
        Assert.Contains($"  combined: \"{Sha256(hashed)}\"\n", result);
        Assert.Contains("    - source: \"manual\"\n      time: \"2026-12-14T10:00:00+11:00\"\n"
            + "      form: \"3 balls drawn from 40, numbered 1 to 40, in the order drawn\"\n"
            + "      used: true\n      value: \"7,23,31\"\ndraws:\n", result);
        Assert.Contains("Seed: manual draw at 2026-12-14T10:00:00+11:00: used, 7,23,31", output);
    }

    [Fact]
    public void The_same_numbers_typed_differently_give_the_same_result()
    {
        Assert.Equal(Drawn(Manual, "7,23,31").Result, Drawn(Manual, " 07 , 23 ,031").Result);
        Assert.NotEqual(Drawn(Manual, "7,23,31").Result, Drawn(Manual, "7,31,23").Result);
    }

    [Fact]
    public void A_manual_draw_comes_last_with_the_other_sources()
    {
        var (published, result, _) = Drawn(Manual + SharedSeedTests.AllSources, "7,23,31");
        var hashed = result[(result.IndexOf("  hashed_text: |-\n") + 18)..result.IndexOf("  sources:\n")];
        var lines = hashed.TrimEnd('\n').Split('\n').Select(l => l.Trim().Split(' ')[0]).ToList();
        Assert.Equal(new[] { "VerifiableDraw", "nist", "bitcoin", "drand", "ethereum", "manual" }, lines);
        var r = Verify.Run(Encoding.UTF8.GetBytes(published), Encoding.UTF8.GetBytes(result), (_, _) => null);
        Assert.True(r.Verified, r.Failure);
    }

    [Theory]
    [InlineData(new string[0], "its numbers are needed: give them with --manual")]
    [InlineData(new[] { "--manual", "7; 23" }, "isn't whole numbers separated by commas")]
    [InlineData(new[] { "--manual" }, "--manual needs the numbers drawn")]
    public void Draw_needs_good_numbers(string[] options, string message)
    {
        var dir = TestFiles.TempDir();
        try
        {
            var request = Path.Combine(dir, "test.yaml");
            File.WriteAllText(request, SharedSeedTests.Request(Manual));
            var http = SharedSeedTests.Internet();
            Assert.Equal(0, SharedSeedTests.Run(http, () => SharedSeedTests.Later, "publish", request).Exit);
            var (exit, output, errors) = SharedSeedTests.Run(http, () => SharedSeedTests.Later,
                new[] { "draw", Path.Combine(dir, "test.draw.yaml") }.Concat(options).ToArray());
            Assert.Equal(1, exit);
            Assert.Contains(message, output + errors);
            Assert.False(File.Exists(Path.Combine(dir, "test.result.yaml")));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Numbers_for_a_published_draw_file_with_no_manual_draw_are_refused()
    {
        var dir = TestFiles.TempDir();
        try
        {
            var request = Path.Combine(dir, "test.yaml");
            File.WriteAllText(request, SharedSeedTests.Request("  bitcoin: 980062\n"));
            var http = SharedSeedTests.Internet();
            Assert.Equal(0, SharedSeedTests.Run(http, () => SharedSeedTests.Later, "publish", request).Exit);
            var (exit, _, errors) = SharedSeedTests.Run(http, () => SharedSeedTests.Later,
                "draw", Path.Combine(dir, "test.draw.yaml"), "--manual", "7,23,31");
            Assert.Equal(1, exit);
            Assert.Contains("--manual is given, but the published draw file names no manual draw", errors);
        }
        finally { Directory.Delete(dir, true); }
    }

    // ------------------------------------------------- verifying

    [Fact]
    public void Verify_checks_the_numbers_form_and_says_what_it_cannot_show()
    {
        var (published, result, _) = Drawn(Manual, "7,23,31");
        var r = Verify.Run(Encoding.UTF8.GetBytes(published), Encoding.UTF8.GetBytes(result), (_, _) => null);
        Assert.True(r.Verified, r.Failure);
        Assert.Contains(r.Checked, c => c.StartsWith("Seed: manual draw at 2026-12-14T10:00:00+11:00: used, 7,23,31."));
        Assert.Contains(r.NotChecked, c => c.Contains("that 7,23,31 are the numbers drawn (3 balls drawn from 40")
            && c.Contains("The VEC's record of the draw shows them."));
    }

    [Theory]
    [InlineData("value: \"7,23,31\"", "value: \"7,23,32\"", "")]
    [InlineData("value: \"7,23,31\"", "value: \"07,23,31\"", "aren't written as the program writes them")]
    [InlineData("value: \"7,23,31\"", "value: \"7, 23, 31\"", "aren't written as the program writes them")]
    [InlineData("form: \"3 balls drawn", "form: \"4 balls drawn", "")]
    public void Changed_numbers_or_form_are_caught(string from, string to, string message)
    {
        var (published, result, _) = Drawn(Manual, "7,23,31");
        var r = Verify.Run(Encoding.UTF8.GetBytes(published), Encoding.UTF8.GetBytes(result.Replace(from, to)), (_, _) => null);
        Assert.False(r.Verified);
        Assert.Contains(message, r.Failure);
    }
}
