using System.Text;

namespace VerifiableDraw.Tests;

// A full state election, drawn from the real seed sources: the 2026 draw
// request in BallotDraw/Data/Candidates, published and drawn with the example
// version. See ReadMe.md.
public class ElectionTests
{
    [Fact]
    public void Publishing_the_2026_request_gives_the_published_draw_file_byte_for_byte()
    {
        var request = DrawRequest.Read(File.ReadAllBytes(TestFiles.StateRequest(2026)));
        Assert.True(request.Ok, string.Join("\n", request.Problems));
        Assert.Equal(File.ReadAllText(TestFiles.State(2026, ".draw.yaml")),
            PublishedDrawFile.Write(request.Plan, TestFiles.ExampleVersion));
        Assert.Equal(101, request.Plan.Draws.Count);
    }

    [Fact]
    public void The_2026_fingerprint_files_are_right()
    {
        foreach (var ending in new[] { ".draw.yaml", ".result.yaml" })
            Assert.Equal(Draw.FingerprintFile(Draw.Sha256Hex(File.ReadAllBytes(TestFiles.State(2026, ending))), "candidates_2026" + ending),
                File.ReadAllText(TestFiles.State(2026, ending + ".sha256")));
    }

    [Fact]
    public void The_2026_result_verifies()
    {
        // With the real check of NIST's certificate, as at the pulse's time.
        var output = new StringWriter();
        var errors = new StringWriter();
        int exit = Cli.Run(new[] { "verify", TestFiles.State(2026, ".draw.yaml"), TestFiles.State(2026, ".result.yaml") },
            output, errors, "test");
        var text = output.ToString().ReplaceLineEndings("\n");
        Assert.True(exit == 0, text + errors);
        Assert.Contains("Draws: drew 101 draws again.", text);
        Assert.Contains("7cb3f649165843e5f5a0469542f0dc076892410000f3107d14085312b8d87d4d", text);
        Assert.EndsWith("Verified.\n", text);
    }

    [Fact]
    public void A_changed_order_in_the_2026_result_is_caught()
    {
        var result = File.ReadAllText(TestFiles.State(2026, ".result.yaml"));
        // Swap the first two entries of the first draw.
        int a = result.IndexOf("      - position: 1\n        entry: ") + "      - position: 1\n".Length;
        int aEnd = result.IndexOf('\n', a) + 1;
        int b = result.IndexOf("        entry: ", aEnd);
        int bEnd = result.IndexOf('\n', b) + 1;
        Assert.StartsWith("      - position: 2\n", result[aEnd..b]);
        var swapped = result[..a] + result[b..bEnd] + result[aEnd..b] + result[a..aEnd] + result[bEnd..];
        Assert.NotEqual(result, swapped);
        var r = Verify.Run(File.ReadAllBytes(TestFiles.State(2026, ".draw.yaml")), Encoding.UTF8.GetBytes(swapped), (_, _) => null);
        Assert.False(r.Verified);
    }
}
