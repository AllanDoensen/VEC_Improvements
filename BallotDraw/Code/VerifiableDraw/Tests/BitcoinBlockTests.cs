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

    const int Block = 980062;
    const string Hash = "00000000000000000001ac89b413695edaf77578e568307c08bdb833ac237243";

    // A fake Esplora provider. It serves the saved blocks. Below them it makes
    // up block hashes, which the module never needs.
    internal class FakeProvider : HttpMessageHandler
    {
        public string Base = "";
        public int Tip = 980069;
        public Dictionary<int, string> Hashes = Saved.ToDictionary(s => s.Height, s => s.Hash);
        public Dictionary<string, string> HeaderFor = Saved.ToDictionary(s => s.Hash, s => s.Header);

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
                    }));
            else if (parts.Length == 3 && parts[0] == "block" && parts[2] == "header")
                body = HeaderFor.GetValueOrDefault(parts[1]);
            return Task.FromResult(body == null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }

    // Two fake providers behind one HttpClient, at different addresses.
    internal class TwoProviders(FakeProvider first, FakeProvider second) : HttpMessageHandler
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

    static async Task<string> Fails(BitcoinBlock bitcoin, int height) =>
        (await Assert.ThrowsAsync<SeedSourceException>(() => bitcoin.GetBlockAtHeightAsync(height))).Message;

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

    // ------------------------------------------------ the block at a height

    [Fact]
    public async Task Gives_the_block_at_the_height()
    {
        var result = await Fake().Bitcoin.GetBlockAtHeightAsync(Block);
        Assert.Equal(Block, result.Block.Height);
        Assert.Equal(Hash, result.Value);
        Assert.Equal(2, result.BlocksOnTop);
        Assert.Equal(new[] { Block - 1, Block, Block + 1, Block + 2 }, result.Headers.Select(h => h.Height));
        Assert.Equal(new[] { "first.test", "second.test" }, result.Sources);
    }

    [Fact]
    public async Task A_block_not_yet_mined_is_reported()
    {
        var (bitcoin, first, _) = Fake();
        first.Tip = Block - 3;
        Assert.Contains("hasn't been mined yet", await Fails(bitcoin, Block));
    }

    [Fact]
    public async Task A_block_without_enough_blocks_on_top_is_not_used_yet()
    {
        var (bitcoin, first, _) = Fake();
        first.Tip = Block + 1;
        Assert.Contains("only 1 block on top", await Fails(bitcoin, Block));
    }

    [Fact]
    public async Task A_second_provider_that_is_behind_is_refused()
    {
        var (bitcoin, _, second) = Fake();
        second.Tip = Block + 1;
        Assert.Contains("only 1 block on top of it at second.test", await Fails(bitcoin, Block));
    }

    [Fact]
    public async Task The_number_of_blocks_on_top_can_be_changed()
    {
        var first = new FakeProvider { Base = "https://first.test/api", Tip = Block + 5 };
        var second = new FakeProvider { Base = "https://second.test/api" };
        var bitcoin = new BitcoinBlock(new HttpClient(new TwoProviders(first, second)), first.Base, second.Base, blocksOnTop: 6);
        Assert.Contains("Wait for 6", await Fails(bitcoin, Block));
    }

    [Fact]
    public async Task A_header_that_does_not_match_its_hash_is_refused()
    {
        var (bitcoin, first, _) = Fake();
        first.HeaderFor[Hash] = Saved.Single(s => s.Height == Block + 1).Header;
        Assert.Contains("doesn't match its hash", await Fails(bitcoin, Block));
    }

    [Fact]
    public async Task Blocks_that_do_not_link_are_refused_even_when_providers_agree()
    {
        // Both providers put a real block from elsewhere at height Block + 1.
        var (bitcoin, first, second) = Fake();
        var elsewhere = Saved.Single(x => x.Height == Block + 5).Hash;
        first.Hashes[Block + 1] = elsewhere;
        second.Hashes[Block + 1] = elsewhere;
        Assert.Contains("doesn't link", await Fails(bitcoin, Block));
    }

    [Fact]
    public async Task Providers_that_disagree_are_refused()
    {
        var (bitcoin, _, second) = Fake();
        second.Hashes[Block + 2] = new string('0', 20) + new string('a', 44);
        Assert.Contains("disagree about block 980064", await Fails(bitcoin, Block));
    }

    [Fact]
    public async Task Providers_that_disagree_about_the_block_before_are_refused()
    {
        var (bitcoin, _, second) = Fake();
        second.Hashes[Block - 1] = new string('0', 20) + new string('b', 44);
        Assert.Contains("disagree about block 980061", await Fails(bitcoin, Block));
    }

    // -------------------------------------------------- command line

    [Fact]
    public void The_seed_command_needs_a_block_height()
    {
        var errors = new StringWriter();
        Assert.Equal(1, Cli.Run(new[] { "seed", "bitcoin", "2026-12-14T00:00:00Z" }, new StringWriter(), errors));
        Assert.Contains("isn't a block height", errors.ToString());
    }

    // ------------------------------------------- the real providers

    // Talks to the real providers, so it only runs when asked. From BallotDraw/:
    //   dotnet test --project Code/VerifiableDraw/Tests -- --explicit only
    [Fact(Explicit = true)]
    public async Task The_real_providers_give_the_saved_block()
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("VerifiableDraw-tests");
        var result = await new BitcoinBlock(http).GetBlockAtHeightAsync(Block);
        Assert.Equal(Hash, result.Value);
    }
}
