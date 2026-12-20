using System.Text;

namespace VerifiableDraw.Tests;

// Full state elections: the draw requests in BallotDraw/Data/Candidates,
// published and drawn with the example version. 2026 was drawn from the real
// internet seed sources; 2018 and 2022 from a public manual draw, with
// numbers made up for the example. See ReadMe.md.
public class ElectionTests
{
    // Each year's draws, and its seed, checked separately with sha256sum for
    // 2018 and 2022 (see ReadMe.md).
    public static TheoryData<int, int, string> Elections => new()
    {
        { 2018, 100, "c8e377796c65192f1692e0eccefb49f645713c1662ca8e228f803c7d0e786251" },
        { 2022, 101, "542012cd1ebd4e16e6bf4f3aa1f2938fae7c4f1f3ee4e5e144d7ec1451b2780b" },
        { 2026, 101, "7cb3f649165843e5f5a0469542f0dc076892410000f3107d14085312b8d87d4d" },
    };

    [Theory]
    [MemberData(nameof(Elections))]
    public void Publishing_the_request_gives_the_published_draw_file_byte_for_byte(int year, int draws, string seed)
    {
        _ = seed;
        var request = DrawRequest.Read(File.ReadAllBytes(TestFiles.StateRequest(year)));
        Assert.True(request.Ok, string.Join("\n", request.Problems));
        Assert.Equal(File.ReadAllText(TestFiles.State(year, ".draw.yaml")),
            PublishedDrawFile.Write(request.Plan, TestFiles.ExampleVersion));
        Assert.Equal(draws, request.Plan.Draws.Count);
    }

    [Theory]
    [InlineData(2018)]
    [InlineData(2022)]
    [InlineData(2026)]
    public void The_fingerprint_files_are_right(int year)
    {
        foreach (var ending in new[] { ".draw.yaml", ".result.yaml" })
            Assert.Equal(Draw.FingerprintFile(Draw.Sha256Hex(File.ReadAllBytes(TestFiles.State(year, ending))), $"candidates_{year}" + ending),
                File.ReadAllText(TestFiles.State(year, ending + ".sha256")));
    }

    [Theory]
    [MemberData(nameof(Elections))]
    public void The_result_verifies(int year, int draws, string seed)
    {
        // NIST's certificate is checked against the chain in the evidence.
        var output = new StringWriter();
        var errors = new StringWriter();
        int exit = Cli.Run(new[] { "verify", TestFiles.State(year, ".draw.yaml"), TestFiles.State(year, ".result.yaml") },
            output, errors, "test");
        var text = output.ToString().ReplaceLineEndings("\n");
        Assert.True(exit == 0, text + errors);
        Assert.Contains($"Draws: drew {draws} draws again.", text);
        Assert.Contains(seed, text);
        Assert.EndsWith("Verified.\n", text);
    }

    [Theory]
    [InlineData(2018, "12,31,7,25,3,38,19,6,33,21")]
    [InlineData(2022, "27,4,15,36,9,22,1,30,18,11")]
    public void The_manual_draw_years_record_their_numbers(int year, string numbers)
    {
        var result = File.ReadAllText(TestFiles.State(year, ".result.yaml"));
        Assert.Contains("    - source: \"manual\"\n", result);
        Assert.Contains($"      value: \"{numbers}\"\n", result);
        Assert.DoesNotContain("source: \"nist\"", result);
        Assert.DoesNotContain("source: \"bitcoin\"", result);
    }

    [Theory]
    [InlineData(2018)]
    [InlineData(2022)]
    [InlineData(2026)]
    public void A_changed_order_is_caught(int year)
    {
        var result = File.ReadAllText(TestFiles.State(year, ".result.yaml"));
        // Swap the first two entries of the first draw.
        int a = result.IndexOf("      - position: 1\n        entry: ") + "      - position: 1\n".Length;
        int aEnd = result.IndexOf('\n', a) + 1;
        int b = result.IndexOf("        entry: ", aEnd);
        int bEnd = result.IndexOf('\n', b) + 1;
        Assert.StartsWith("      - position: 2\n", result[aEnd..b]);
        var swapped = result[..a] + result[b..bEnd] + result[aEnd..b] + result[a..aEnd] + result[bEnd..];
        Assert.NotEqual(result, swapped);
        var r = Verify.Run(File.ReadAllBytes(TestFiles.State(year, ".draw.yaml")), Encoding.UTF8.GetBytes(swapped));
        Assert.False(r.Verified);
    }
}
