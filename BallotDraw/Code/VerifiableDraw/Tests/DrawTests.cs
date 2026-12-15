namespace VerifiableDraw.Tests;

public class DrawTests
{
    // ---------------------------------------------------------- seat seeds

    // Both expected seeds were checked with a standard tool, for example:
    //   printf 'VerifiableDraw v2\n<test seed>\nAssembly\nAlbert Park District' | sha256sum
    [Theory]
    [InlineData("Assembly", "Albert Park District", "275a6ffa767fab524abfaefa1e00f0266f08240ae351bec9f78494e63db9c161")]
    [InlineData("Council", "Northern Victoria Region", "4f374fdbe782ec683777e4ea5231049de74869addb41667b4bf8c9c3b416b049")]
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

    const string Seed = TestFiles.TestSeedHex;
    const string SeedUpper = "235BE5AB8EA6A27A89E1B5C8B98A53EAC4A791F3263C173420ABA8DEA3283363";

    [Theory]
    [InlineData(Seed)]
    [InlineData(SeedUpper)]
    [InlineData("  " + SeedUpper + " \n")]
    public void Seed_is_tidied_to_lowercase_hex(string given)
    {
        Assert.Equal(Seed, Draw.NormaliseSeed(given));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("00")]                                    // too short, though even
    [InlineData("abcd")]
    [InlineData("235be5ab8ea6a27a89e1b5c8b98a53eac4a791f3263c173420aba8dea328336")]   // 63 digits
    [InlineData(Seed + "0")]                              // 65 digits
    [InlineData(Seed + "00")]                             // 66 digits (33 bytes)
    [InlineData(Seed + Seed)]                             // 128 digits (64 bytes)
    [InlineData("x35be5ab8ea6a27a89e1b5c8b98a53eac4a791f3263c173420aba8dea3283363")]   // not hexadecimal
    [InlineData("0x" + Seed)]                             // no prefixes
    [InlineData("235be5ab8ea6a27a89e1b5c8b98a53ea c4a791f3263c173420aba8dea3283363")]  // no spaces inside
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
}
