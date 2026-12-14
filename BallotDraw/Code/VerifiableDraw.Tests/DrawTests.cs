using YamlDotNet.Core;

namespace VerifiableDraw.Tests;

public class DrawTests
{
    // ---------------------------------------------------------- seat seeds

    // Both expected seeds were checked with a standard tool, for example:
    //   printf 'VerifiableDraw v1\n<test seed>\nAssembly\nAlbert Park District' | sha256sum
    [Theory]
    [InlineData("Assembly", "Albert Park District", "4607749e7ea6f6002c743c677e696ce9a89c8d2d0f46ae412bd5290439321388")]
    [InlineData("Council", "Northern Victoria Region", "b67ebeb7afcd0110588a5283552c3842a1c5f152b57bf54c250b64b44565f1fb")]
    public void Seat_seed_is_the_known_value(string house, string seat, string expected)
    {
        var seed = Draw.SeatSeed(TestFiles.TestSeedHex, house, seat);
        Assert.Equal(expected, Convert.ToHexStringLower(seed));
    }

    [Fact]
    public void Seat_seed_changes_with_the_seat_house_and_shared_seed()
    {
        var baseSeed = Draw.SeatSeed(TestFiles.TestSeedHex, "Assembly", "Albert Park District");
        Assert.NotEqual(baseSeed, Draw.SeatSeed(TestFiles.TestSeedHex, "Assembly", "Altona District"));
        Assert.NotEqual(baseSeed, Draw.SeatSeed(TestFiles.TestSeedHex, "Council", "Albert Park District"));
        Assert.NotEqual(baseSeed, Draw.SeatSeed("00" + TestFiles.TestSeedHex, "Assembly", "Albert Park District"));
        // The seat name must match exactly.
        Assert.NotEqual(baseSeed, Draw.SeatSeed(TestFiles.TestSeedHex, "Assembly", "Albert Park"));
    }

    // ------------------------------------------------------- ballot order

    [Fact]
    public void Ballot_order_uses_each_candidate_once()
    {
        var candidates = Enumerable.Range(1, 9).Select(i => new Candidate($"CANDIDATE {i}", null!)).ToList();
        var ballot = Draw.BallotOrder(new Seat("Assembly", "Test District", candidates), TestFiles.TestSeedHex);
        Assert.Equal(candidates.Count, ballot.Count);
        Assert.Equal(candidates.OrderBy(c => c.Name), ballot.OrderBy(c => c.Name));
    }

    [Fact]
    public void Ballot_order_uses_the_seat_seed()
    {
        // The ballot order is the shuffle of the seat's own seed:
        // candidate n in the input goes where the shuffle puts number n.
        var candidates = new[] { "A", "B", "C", "D", "E" }.Select(n => new Candidate(n, null!)).ToList();
        var seat = new Seat("Assembly", "Test District", candidates);
        var order = new BallotDrawRandNumGen.WebApi.BallotDrawHelper()
            .GenerateRandomPositions(5, Draw.SeatSeed(TestFiles.TestSeedHex, "Assembly", "Test District"));
        var expected = order.Select(n => candidates[n - 1]);
        Assert.Equal(expected, Draw.BallotOrder(seat, TestFiles.TestSeedHex));
    }

    // ------------------------------------------------------------ seeds

    [Theory]
    [InlineData("abcd", "abcd")]
    [InlineData("ABCD", "abcd")]
    [InlineData("  0aF9 \n", "0af9")]
    public void Seed_is_tidied_to_lowercase_hex(string given, string expected)
    {
        Assert.Equal(expected, Draw.NormaliseSeed(given));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]       // odd number of digits
    [InlineData("xyz1")]      // not hexadecimal
    [InlineData("0x1234")]    // no prefixes
    [InlineData("12 34")]     // no spaces inside
    public void Bad_seeds_are_rejected(string given)
    {
        Assert.Throws<ArgumentException>(() => Draw.NormaliseSeed(given));
    }

    // ---------------------------------------------------------- quoting

    [Theory]
    [InlineData("SMITH, Jo", "\"SMITH, Jo\"")]
    [InlineData("O'BRIEN", "\"O'BRIEN\"")]
    [InlineData("a\"b", "\"a\\\"b\"")]
    [InlineData("a\\b", "\"a\\\\b\"")]
    [InlineData("a\nb", "\"a\\u000ab\"")]
    [InlineData("a\tb", "\"a\\u0009b\"")]
    [InlineData("DOLEJŠÍ", "\"DOLEJŠÍ\"")]
    [InlineData("NO", "\"NO\"")]
    [InlineData("", "\"\"")]
    public void Text_is_quoted_for_yaml(string given, string expected)
    {
        Assert.Equal(expected, Draw.Q(given));
    }

    // ------------------------------------------------------ reading input

    [Fact]
    public void Input_keeps_seats_and_candidates_in_file_order()
    {
        var path = TestFiles.TempFile("""
            assembly:
              "Zeta District":
                candidates:
                  - name: "ZED, Zoe"
                    party: "Party Z"
                  - name: "ABLE, Amy"
              "Alpha District":
                candidates:
                  - name: "ONLY, One"
            council:
              "Beta Region":
                candidates:
                  - name: "BEE, Bob"
                    party: "Party B"
            """);
        try
        {
            var seats = Draw.ReadInput(path);
            Assert.Equal(new[] { "Zeta District", "Alpha District", "Beta Region" }, seats.Select(s => s.Name));
            Assert.Equal(new[] { "Assembly", "Assembly", "Council" }, seats.Select(s => s.House));
            Assert.Equal(new Candidate("ZED, Zoe", "Party Z"), seats[0].Candidates[0]);
            Assert.Equal(new Candidate("ABLE, Amy", null!), seats[0].Candidates[1]);
            Assert.Single(seats[1].Candidates);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Input_may_have_only_one_house()
    {
        var path = TestFiles.TempFile("""
            council:
              "Beta Region":
                candidates:
                  - name: "BEE, Bob"
            """);
        try
        {
            var seat = Assert.Single(Draw.ReadInput(path));
            Assert.Equal("Council", seat.House);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_seat_with_no_candidates_is_rejected()
    {
        var path = TestFiles.TempFile("""
            assembly:
              "Empty District":
                candidates: []
            """);
        try
        {
            Assert.Throws<InvalidDataException>(() => Draw.ReadInput(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Broken_yaml_is_rejected()
    {
        var path = TestFiles.TempFile("assembly:\n  \"Bad District\":\n    candidates: [\n");
        try
        {
            Assert.ThrowsAny<YamlException>(() => Draw.ReadInput(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_candidate_with_no_name_is_rejected()
    {
        var path = TestFiles.TempFile("""
            assembly:
              "Bad District":
                candidates:
                  - party: "Party X"
            """);
        try
        {
            Assert.Throws<KeyNotFoundException>(() => Draw.ReadInput(path));
        }
        finally { File.Delete(path); }
    }
}
