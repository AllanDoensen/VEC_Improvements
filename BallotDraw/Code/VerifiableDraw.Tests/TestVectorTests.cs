namespace VerifiableDraw.Tests;

// Runs the draw on the inputs in TestData and checks the results match the
// expected files exactly. See ReadMe.md.
public class TestVectorTests
{
    public static TheoryData<string, string> Vectors()
    {
        var data = new TheoryData<string, string>();
        foreach (var input in Directory.GetFiles(Path.Combine(TestFiles.TestData, "input"), "*.yaml").Order())
            data.Add(input, Expected(input));
        foreach (var year in new[] { 2018, 2022, 2026 })
            data.Add(TestFiles.Candidates(year), Expected(TestFiles.Candidates(year)));
        return data;
    }

    static string Expected(string input) =>
        Path.Combine(TestFiles.TestData, "expected", Path.GetFileNameWithoutExtension(input) + ".result.yaml");

    [Theory]
    [MemberData(nameof(Vectors))]
    public void Result_matches_the_expected_file(string input, string expected)
    {
        var check = InputCheck.Run(File.ReadAllBytes(input));
        Assert.Empty(check.Problems);
        var actual = Draw.WriteOutput(Path.GetFileName(input), check.Sha256, TestFiles.TestSeedHex, "test", check.Seats);
        // The version line names the git commit, so it changes with every
        // commit. Everything else must match exactly.
        Assert.Equal(WithoutVersion(File.ReadAllText(expected)), WithoutVersion(actual));
    }

    [Fact]
    public void Every_expected_file_has_an_input()
    {
        var inputs = Vectors().Select(row => (string)row.Data.Item2).ToHashSet();
        foreach (var file in Directory.GetFiles(Path.Combine(TestFiles.TestData, "expected")))
            Assert.Contains(file, inputs);
    }

    // Single-seat test: drawing one seat on its own gives exactly the same seed
    // and ballot as drawing it with every other seat.
    [Theory]
    [InlineData("candidates_2018_AlbertPark.yaml")]
    [InlineData("candidates_2018_Altona.yaml")]
    public void A_seat_drawn_alone_matches_the_full_draw(string file)
    {
        var full = Seats(TestFiles.Candidates(2018));
        foreach (var seat in Seats(Path.Combine(TestFiles.TestData, "input", file)))
        {
            var same = Assert.Single(full, s => s.House == seat.House && s.Name == seat.Name);
            Assert.Equal(same.Candidates, seat.Candidates);
            Assert.Equal(Draw.SeatSeed(TestFiles.TestSeedHex, same.House, same.Name),
                         Draw.SeatSeed(TestFiles.TestSeedHex, seat.House, seat.Name));
            Assert.Equal(Draw.BallotOrder(same, TestFiles.TestSeedHex), Draw.BallotOrder(seat, TestFiles.TestSeedHex));
        }
    }

    [Fact]
    public void The_same_input_and_seed_always_give_identical_output()
    {
        var input = TestFiles.Candidates(2026);
        var check = InputCheck.Run(File.ReadAllBytes(input));
        var first = Draw.WriteOutput("input.yaml", check.Sha256, TestFiles.TestSeedHex, "test", Seats(input));
        var second = Draw.WriteOutput("input.yaml", check.Sha256, TestFiles.TestSeedHex, "test", Seats(input));
        Assert.Equal(first, second);
    }

    static List<Seat> Seats(string path) => InputCheck.Run(File.ReadAllBytes(path)).Seats;

    static string WithoutVersion(string text) =>
        string.Join("\n", text.Split('\n').Where(line => !line.StartsWith("  version: ")));
}
