namespace VerifiableDraw.Tests;

// Tests for the draw itself: draw seeds, each draw's seed, and the order.
// The known values were worked out with sha256sum, as the guides show.
public class DrawTests
{
    // printf 'VerifiableDraw v3\nNepean District' | sha256sum
    [Theory]
    [InlineData("Nepean District", "a37da5edc44a5841c4807d08a9f6a82601583d921e083efa54399804ee8136fd")]
    [InlineData("Narracan District", "bd0076509858ec0a5e6d6ae943330e61a0de9d9538727ff28451881fb037f643")]
    [InlineData("Northcote District", "1cf97b4948e1418f027af2e084ce2eae0cce683ec46d688e1355b24d5982d171")]
    [InlineData("Northern Metropolitan Region, groups", "3924e8438b186723a160f3cb3f608b59d23ce5d7779aaf3cc707ccc954ff184f")]
    [InlineData("Northern Metropolitan Region, ungrouped candidates", "c82b4cfd86a29110d33eea0a7207332149c92477de1a784a909570db54a7012f")]
    public void Draw_seed_is_the_known_value(string name, string expected) => Assert.Equal(expected, Draw.DrawSeed(name));

    // printf 'VerifiableDraw v3\n4699b1...\na37da5...' | sha256sum, as in guide 05.
    const string NepeanSeed = "4699b123c69407847590700791c1ff886de938872d15594164ed5aafae781dd4";

    [Fact]
    public void A_draws_seed_is_the_known_value()
    {
        Assert.Equal("d916171bc15fa69950b8c2c9aa921bded684e9c5530f41d72220ea1905e421e5",
            Convert.ToHexStringLower(Draw.SeedFor(NepeanSeed, Draw.DrawSeed("Nepean District"))));
    }

    [Fact]
    public void The_Nepean_order_is_the_one_in_guide_05()
    {
        var entries = new List<string>
        {
            "ANGELICO, Peter (Libertarian)", "HEALY, Sianan (The Greens)", "HERCUS, Darren (Pauline Hanson's One Nation)",
            "HUTCHISON, Tracee", "MARSH, Anthony (Liberal)", "SMITH, Reade (Affordable Housing Now – Sustainable Australia Party)",
            "THOMPSON, Renee (Legalise Cannabis)", "WILDE, Milton (End Mass Immigration – Reform AU)",
        };
        var order = Draw.Order(entries, Draw.SeedFor(NepeanSeed, Draw.DrawSeed("Nepean District")));
        Assert.Equal(new[] { "WILDE", "HERCUS", "MARSH", "THOMPSON", "HEALY", "ANGELICO", "SMITH", "HUTCHISON" },
            order.Select(e => e[..e.IndexOf(',')]));
    }

    [Fact]
    public void Each_draw_gets_its_own_seed()
    {
        Assert.NotEqual(Draw.SeedFor(NepeanSeed, Draw.DrawSeed("A")), Draw.SeedFor(NepeanSeed, Draw.DrawSeed("B")));
        Assert.NotEqual(Draw.SeedFor(NepeanSeed, Draw.DrawSeed("A")), Draw.SeedFor(TestFiles.TestSeedHex, Draw.DrawSeed("A")));
    }

    [Fact]
    public void Every_entry_is_used_once()
    {
        var entries = Enumerable.Range(1, 30).Select(i => $"E{i:00}").ToList();
        var order = Draw.Order(entries, TestFiles.TestSeed);
        Assert.Equal(entries, order.OrderBy(e => e));
        Assert.NotEqual(entries, order);
    }

    [Fact]
    public void A_draw_with_one_entry_puts_it_first()
    {
        Assert.Equal(new[] { "Only" }, Draw.Order(new() { "Only" }, TestFiles.TestSeed));
    }

    [Fact]
    public void A_fingerprint_file_is_in_sha256sum_form()
    {
        Assert.Equal("abc  x.yaml\n", Draw.FingerprintFile("abc", "x.yaml"));
    }
}
