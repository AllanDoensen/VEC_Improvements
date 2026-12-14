using BallotDrawRandNumGen.WebApi;

namespace VerifiableDraw.Tests;

public class SeededRandomTests
{
    // The expected numbers were worked out without this code, from the
    // SHA-256 blocks of the test seed:
    //   block k = SHA-256(seed bytes + k as 8 bytes, most significant first)
    //   block 0 = 0fbcf3b685f62741b233800227ca807fadda91c1d2e5bc0ed48cddfc7e7c4779
    //   block 1 = 7968a020177abf9ace8ef39e8c6b0d1cbef531d4c1675ded7ae6f0ad7e89e5e7
    // For example, in bash:
    //   { printf "$SEED" | xxd -r -p; printf '%016x' 0 | xxd -r -p; } | sha256sum
    // Each block is read as eight 32-bit numbers, most significant byte first.

    [Fact]
    public void Gives_the_known_stream_for_the_test_seed()
    {
        // With a range of 2^30, no number is ever thrown away, so each
        // result is the 32-bit number with its top two bits removed.
        // Ten numbers cross from block 0 into block 1.
        var random = new SeededRandom(TestFiles.TestSeed);
        var expected = new[]
        {
            264041398, 100017985, 842235906, 667582591, 769298881,
            317045774, 344776188, 1048332153, 963158048, 393920410,
        };
        var actual = expected.Select(_ => random.GetInt32(1 << 30)).ToArray();
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Throws_away_numbers_that_would_favour_small_values()
    {
        // With a range of 1,500,000,000, two ranges fit in 2^32 with
        // 1,294,967,296 left over, so numbers of 3,000,000,000 or more
        // are thrown away. In the test seed's stream, numbers 6, 7, 11, 13
        // and 14 are thrown away (3538271246, 3566001660, 3465474974,
        // 3203740116 and 3244776941).
        var random = new SeededRandom(TestFiles.TestSeed);
        var expected = new[]
        {
            264041398, 747501633, 1489719554, 667582591, 1416782529,
            622073977, 536899872, 393920410, 855825948, 561955245, 622966503,
        };
        var actual = expected.Select(_ => random.GetInt32(1_500_000_000)).ToArray();
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Same_seed_gives_the_same_numbers()
    {
        var a = new SeededRandom(TestFiles.TestSeed);
        var b = new SeededRandom(TestFiles.TestSeed);
        for (int i = 0; i < 1000; i++)
            Assert.Equal(a.GetInt32(97), b.GetInt32(97));
    }

    [Fact]
    public void Different_seeds_give_different_numbers()
    {
        var a = new SeededRandom(TestFiles.SeedFrom("a"));
        var b = new SeededRandom(TestFiles.SeedFrom("b"));
        var first = Enumerable.Range(0, 20).Select(_ => a.GetInt32(1000)).ToArray();
        var second = Enumerable.Range(0, 20).Select(_ => b.GetInt32(1000)).ToArray();
        Assert.NotEqual(first, second);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(7)]
    [InlineData(1_500_000_000)]
    [InlineData(int.MaxValue)]
    public void Results_are_always_in_range(int maxExclusive)
    {
        var random = new SeededRandom(TestFiles.TestSeed);
        for (int i = 0; i < 1000; i++)
        {
            int n = random.GetInt32(maxExclusive);
            Assert.InRange(n, 0, maxExclusive - 1);
        }
    }

    [Fact]
    public void Changing_the_seed_array_afterwards_has_no_effect()
    {
        var seed = TestFiles.TestSeed;
        var random = new SeededRandom(seed);
        Array.Clear(seed);
        Assert.Equal(264041398, random.GetInt32(1 << 30));
    }

    [Fact]
    public void Rejects_a_missing_or_empty_seed()
    {
        Assert.Throws<ArgumentException>(() => new SeededRandom(null!));
        Assert.Throws<ArgumentException>(() => new SeededRandom(Array.Empty<byte>()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Rejects_a_range_of_zero_or_less(int maxExclusive)
    {
        var random = new SeededRandom(TestFiles.TestSeed);
        Assert.Throws<ArgumentOutOfRangeException>(() => random.GetInt32(maxExclusive));
    }
}
