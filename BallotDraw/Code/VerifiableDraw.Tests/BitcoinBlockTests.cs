using System.Net;
using System.Numerics;
using System.Text.Json;
using VerifiableDraw.Sources;

namespace VerifiableDraw.Tests;

// Tests for the Bitcoin block module. They use 20 real consecutive block
// headers (980050 to 980069, 13-14 December 2026), saved in
// TestData/bitcoin/headers.txt, and two fake providers, so they don't need
// the internet.
public class BitcoinBlockTests
{
    // Each line: height, hash, header (hex).
    static readonly List<(int Height, string Hash, string Header)> Saved =
        File.ReadAllLines(Path.Combine(TestFiles.TestData, "bitcoin", "headers.txt"))
            .Select(line => line.Split(' '))
            .Select(f => (int.Parse(f[0]), f[1], f[2]))
            .ToList();

    static List<BitcoinHeader> Headers(int from, int to) =>
        Saved.Where(s => s.Height >= from && s.Height <= to).Select(s => BitcoinHeader.Parse(s.Height, s.Header)).ToList();

    static readonly DateTimeOffset Midnight = DateTimeOffset.Parse("2026-12-14T00:00:00Z");
    const int Block = 980062;          // the first block whose median time is at or after Midnight
    const string Hash = "00000000000000000001ac89b413695edaf77578e568307c08bdb833ac237243";
    const long Median = 1797206831;    // 2026-12-14T00:07:11Z
    const long PreviousMedian = 1797206283; // 2026-12-13T23:58:03Z

    // A fake Esplora provider. It serves the saved blocks, with the median
    // times worked out from them. Below the saved blocks it makes up blocks
    // with early median times, which is all the search needs.
    class FakeProvider : HttpMessageHandler
    {
        public string Base = "";
        public int Tip = 980069;
        public Dictionary<int, string> Hashes = Saved.ToDictionary(s => s.Height, s => s.Hash);
        public Dictionary<string, string> HeaderFor = Saved.ToDictionary(s => s.Hash, s => s.Header);
        public Dictionary<int, long> MedianTimes = new();

        public FakeProvider()
        {
            var headers = Headers(0, int.MaxValue);
            foreach (var h in headers.Where(h => h.Height >= headers[0].Height + 10))
                MedianTimes[h.Height] = BitcoinBlock.MedianTime(headers, h.Height);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            string path = request.RequestUri!.ToString()[Base.Length..];
            string? body = null;
            var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (path == "/blocks/tip/height")
                body = Tip.ToString();
            else if (parts.Length == 2 && parts[0] == "blocks" && int.TryParse(parts[1], out int height) && height <= Tip)
                body = JsonSerializer.Serialize(Enumerable.Range(0, 10).Select(i => height - i).Where(h => h >= 0)
                    .Select(h => new
                    {
                        id = Hashes.GetValueOrDefault(h, new string('0', 63) + "1"),
                        height = h,
                        mediantime = MedianTimes.GetValueOrDefault(h, 0),
                    }));
            else if (parts.Length == 3 && parts[0] == "block" && parts[2] == "header")
                body = HeaderFor.GetValueOrDefault(parts[1]);
            return Task.FromResult(body == null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }

    // Two fake providers behind one HttpClient, at different addresses.
    class TwoProviders(FakeProvider first, FakeProvider second) : HttpMessageHandler
    {
        readonly HttpMessageInvoker toFirst = new(first), toSecond = new(second);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            (request.RequestUri!.Host == "first.test" ? toFirst : toSecond).SendAsync(request, token);
    }

    static (BitcoinBlock Bitcoin, FakeProvider First, FakeProvider Second) Fake()
    {
        var first = new FakeProvider { Base = "https://first.test/api" };
        var second = new FakeProvider { Base = "https://second.test/api" };
        var http = new HttpClient(new TwoProviders(first, second));
        return (new BitcoinBlock(http, first.Base, second.Base), first, second);
    }

    static async Task<string> Fails(BitcoinBlock bitcoin, DateTimeOffset time) =>
        (await Assert.ThrowsAsync<SeedSourceException>(() => bitcoin.GetBlockAtOrAfterAsync(time))).Message;

    // ------------------------------------------------------- headers

    [Fact]
    public void A_real_header_reads_correctly()
    {
        var header = Headers(Block, Block).Single();
        Assert.Equal(Hash, header.Hash);
        Assert.Equal(Saved.Single(s => s.Height == Block - 1).Hash, header.PreviousHash);
        Assert.True(header.MeetsItsTarget);
    }

    [Fact]
    public void Compact_targets_decode_as_Bitcoin_defines_them()
    {
        // The very first target, from Bitcoin's first block.
        Assert.Equal(new BigInteger(0xffff) << 208, BitcoinHeader.Target(0x1d00ffff));
        Assert.Null(BitcoinHeader.Target(0x1d80ffff)); // negative
        Assert.Null(BitcoinHeader.Target(0x1d000000)); // zero
    }

    [Fact]
    public void A_header_that_is_not_80_bytes_is_refused()
    {
        Assert.Throws<SeedSourceException>(() => BitcoinHeader.Parse(1, "00ff"));
        Assert.Throws<SeedSourceException>(() => BitcoinHeader.Parse(1, "not hex"));
    }

    [Fact]
    public void The_real_headers_pass_the_chain_checks()
    {
        BitcoinBlock.CheckChain(Headers(0, int.MaxValue));
    }

    [Fact]
    public void Median_times_are_worked_out_like_Bitcoins()
    {
        var headers = Headers(0, int.MaxValue);
        Assert.Equal(Median, BitcoinBlock.MedianTime(headers, Block));
        Assert.Equal(PreviousMedian, BitcoinBlock.MedianTime(headers, Block - 1));
    }

    [Fact]
    public void A_missing_header_breaks_the_chain()
    {
        var headers = Headers(0, int.MaxValue);
        headers.RemoveAt(5);
        Assert.Contains("doesn't link", Assert.Throws<SeedSourceException>(() => BitcoinBlock.CheckChain(headers)).Message);
    }

    [Fact]
    public void A_header_from_elsewhere_breaks_the_chain()
    {
        // A real header, but not the one that belongs at this height.
        var headers = Headers(0, int.MaxValue);
        headers[5] = BitcoinHeader.Parse(headers[5].Height, Saved[7].Header);
        Assert.Contains("doesn't link", Assert.Throws<SeedSourceException>(() => BitcoinBlock.CheckChain(headers)).Message);
    }

    [Fact]
    public void A_header_with_an_easy_target_is_refused()
    {
        // A header anyone could make: the easiest target Bitcoin's test networks use.
        var raw = Convert.FromHexString(Saved[0].Header);
        BitConverter.GetBytes(0x207fffffU).CopyTo(raw, 72);
        var fake = BitcoinHeader.Parse(1, Convert.ToHexString(raw));
        Assert.Contains("far too easy", Assert.Throws<SeedSourceException>(() => BitcoinBlock.CheckChain(new() { fake })).Message);
    }

    [Fact]
    public void A_changed_header_fails_its_proof_of_work()
    {
        var raw = Convert.FromHexString(Saved[0].Header);
        raw[40] ^= 1; // part of the transactions' summary (Merkle root)
        var changed = BitcoinHeader.Parse(1, Convert.ToHexString(raw));
        Assert.Contains("proof-of-work", Assert.Throws<SeedSourceException>(() => BitcoinBlock.CheckChain(new() { changed })).Message);
    }

    // ------------------------------------------------- the time rule

    [Fact]
    public async Task Gives_the_first_block_with_a_median_time_at_or_after_the_time()
    {
        var result = await Fake().Bitcoin.GetBlockAtOrAfterAsync(Midnight);
        Assert.Equal(Block, result.Block.Height);
        Assert.Equal(Hash, result.Value);
        Assert.Equal(Median, result.MedianTime);
        Assert.Equal(PreviousMedian, result.PreviousMedianTime);
        Assert.Equal(new[] { "first.test", "second.test" }, result.Sources);
    }

    [Fact]
    public async Task A_median_time_exactly_at_the_time_counts()
    {
        var result = await Fake().Bitcoin.GetBlockAtOrAfterAsync(DateTimeOffset.FromUnixTimeSeconds(Median));
        Assert.Equal(Block, result.Block.Height);
    }

    [Fact]
    public async Task One_second_later_gives_the_next_block()
    {
        var result = await Fake().Bitcoin.GetBlockAtOrAfterAsync(DateTimeOffset.FromUnixTimeSeconds(Median + 1));
        Assert.Equal(Block + 1, result.Block.Height);
    }

    [Fact]
    public async Task Works_with_any_time_zone()
    {
        var melbourne = new DateTimeOffset(2026, 12, 14, 11, 0, 0, TimeSpan.FromHours(11)); // = Midnight UTC
        Assert.Equal(Hash, (await Fake().Bitcoin.GetBlockAtOrAfterAsync(melbourne)).Value);
    }

    [Fact]
    public async Task A_time_with_no_block_yet_is_reported()
    {
        Assert.Contains("No Bitcoin block", await Fails(Fake().Bitcoin, DateTimeOffset.Parse("2030-01-01T00:00:00Z")));
    }

    [Fact]
    public async Task A_block_without_enough_blocks_on_top_is_not_used_yet()
    {
        var (bitcoin, first, _) = Fake();
        first.Tip = Block + 5;
        Assert.Contains("only 5 blocks on top", await Fails(bitcoin, Midnight));
    }

    [Fact]
    public async Task A_provider_that_points_to_the_wrong_block_is_caught()
    {
        // The first provider lies about a median time, so the search lands
        // one block early. The headers show it isn't the first.
        var (bitcoin, first, _) = Fake();
        first.MedianTimes[Block - 1] = Median;
        Assert.Contains("isn't the first", await Fails(bitcoin, Midnight));
    }

    [Fact]
    public async Task A_provider_that_points_to_a_later_block_is_caught()
    {
        // Here the lie makes the search land one block late.
        var (bitcoin, first, _) = Fake();
        first.MedianTimes[Block] = PreviousMedian;
        Assert.Contains("isn't the first", await Fails(bitcoin, Midnight));
    }

    [Fact]
    public async Task A_header_that_does_not_match_its_hash_is_refused()
    {
        var (bitcoin, first, _) = Fake();
        first.HeaderFor[Hash] = Saved.Single(s => s.Height == Block + 1).Header;
        Assert.Contains("doesn't match its hash", await Fails(bitcoin, Midnight));
    }

    [Fact]
    public async Task Providers_that_disagree_are_refused()
    {
        var (bitcoin, _, second) = Fake();
        second.Hashes[Block + 3] = new string('0', 20) + new string('a', 44);
        Assert.Contains("disagree about block 980065", await Fails(bitcoin, Midnight));
    }

    [Fact]
    public async Task A_second_provider_that_is_behind_is_refused()
    {
        var (bitcoin, _, second) = Fake();
        second.Tip = Block + 2;
        Assert.Contains("second.test doesn't have 6 blocks", await Fails(bitcoin, Midnight));
    }

    // -------------------------------------------------- command line

    [Fact]
    public void The_seed_command_refuses_a_time_without_a_zone()
    {
        var errors = new StringWriter();
        Assert.Equal(1, Cli.Run(new[] { "seed", "bitcoin", "2026-12-14" }, new StringWriter(), errors));
        Assert.Contains("time zone", errors.ToString());
    }

    // ------------------------------------------- the real providers

    // Talks to the real providers, so it only runs when asked:
    //   dotnet test --project BallotDraw/Code/VerifiableDraw.Tests -- --explicit only
    [Fact(Explicit = true)]
    public async Task The_real_providers_give_the_saved_block()
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("VerifiableDraw-tests");
        var result = await new BitcoinBlock(http).GetBlockAtOrAfterAsync(Midnight);
        Assert.Equal(Hash, result.Value);
    }
}
