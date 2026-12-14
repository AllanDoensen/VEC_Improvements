using BallotDrawRandNumGen.WebApi;

namespace VerifiableDraw.Tests;

public class BallotDrawHelperTests
{
    [Fact]
    public void Gives_the_known_order_for_the_test_seed()
    {
        // Worked out by hand from the test seed's first five 32-bit numbers
        // (see SeededRandomTests), using the VEC's method: pick from the
        // numbers left, then remove the one picked.
        //   264041398 mod 5 = 3  -> from 1 2 3 4 5 pick 4
        //   2247501633 mod 4 = 1 -> from 1 2 3 5 pick 2
        //   2989719554 mod 3 = 2 -> from 1 3 5 pick 5
        //   667582591 mod 2 = 1  -> from 1 3 pick 3
        //   2916782529 mod 1 = 0 -> from 1 pick 1
        var order = new BallotDrawHelper().GenerateRandomPositions(5, TestFiles.TestSeed);
        Assert.Equal(new[] { 4, 2, 5, 3, 1 }, order);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(15)]
    [InlineData(40)]
    public void Gives_each_position_exactly_once(int count)
    {
        for (int s = 0; s < 50; s++)
        {
            var order = new BallotDrawHelper().GenerateRandomPositions(count, TestFiles.SeedFrom($"seed {s}"));
            Assert.Equal(Enumerable.Range(1, count), order.Order());
        }
    }

    [Fact]
    public void Same_seed_gives_the_same_order()
    {
        var helper = new BallotDrawHelper();
        var first = helper.GenerateRandomPositions(12, TestFiles.TestSeed);
        var second = helper.GenerateRandomPositions(12, TestFiles.TestSeed);
        Assert.Equal(first, second);
    }

    [Fact]
    public void Different_seeds_give_different_orders()
    {
        var helper = new BallotDrawHelper();
        var first = helper.GenerateRandomPositions(12, TestFiles.SeedFrom("a"));
        var second = helper.GenerateRandomPositions(12, TestFiles.SeedFrom("b"));
        Assert.NotEqual(first, second);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Rejects_a_count_of_zero_or_less(int count)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new BallotDrawHelper().GenerateRandomPositions(count, TestFiles.TestSeed));
    }

    [Fact]
    public void Rejects_an_empty_seed()
    {
        Assert.Throws<ArgumentException>(
            () => new BallotDrawHelper().GenerateRandomPositions(5, Array.Empty<byte>()));
    }

    [Fact]
    public void Every_order_is_about_equally_likely()
    {
        // 4 candidates have 24 possible orders. Over 24,000 seeds each
        // should come up about 1,000 times. The seeds are fixed, so this
        // test always gives the same counts; the limits allow about five
        // standard deviations either way.
        var counts = new Dictionary<string, int>();
        var helper = new BallotDrawHelper();
        for (int s = 0; s < 24_000; s++)
        {
            var key = string.Join(",", helper.GenerateRandomPositions(4, TestFiles.SeedFrom($"seed {s}")));
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        Assert.Equal(24, counts.Count);
        Assert.All(counts.Values, n => Assert.InRange(n, 850, 1150));
    }
}
