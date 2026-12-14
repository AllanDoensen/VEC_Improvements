using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using VerifiableDraw.Sources;

namespace VerifiableDraw.Tests;

// Tests for the Ethereum module, using five real consecutive blocks
// (26624785 to 26624789, around midnight UTC on 14 December 2026) saved in
// TestData/ethereum, and fake providers, so they don't need the internet.
public class EthereumTests
{
    static readonly Dictionary<long, string> Saved = Enumerable.Range(26624785, 5)
        .ToDictionary(n => (long)n, n => File.ReadAllText(Path.Combine(TestFiles.TestData, "ethereum", $"block-{n}.json")));

    const long Block = 26624787;   // the first block at or after midnight (00:00:11)
    const string Value = "f498137e5af2b4cd2c21d18a8bce1b7f299178a7c5835f895fc9b6e4c5017b50";
    static readonly DateTimeOffset Midnight = DateTimeOffset.Parse("2026-12-14T00:00:00Z");

    static EthereumHeader Header(long n) => EthereumHeader.Parse(JsonDocument.Parse(Saved[n]).RootElement);

    // A fake JSON-RPC provider. It serves the saved blocks. For any other
    // number it makes up a block 12 seconds per number from the saved ones,
    // which is all the search needs. "finalized" is a block far ahead.
    internal class FakeProvider : HttpMessageHandler
    {
        public Dictionary<long, string> Blocks = new(Saved);
        public long Finalized = 26624900;
        // Blocks given only the first time they're asked for, then the real ones.
        public Dictionary<long, string> FirstAnswer = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var call = JsonNode.Parse(await request.Content!.ReadAsStringAsync(token))!;
            string tag = call["params"]![0]!.GetValue<string>();
            long n = tag == "finalized" ? Finalized : Convert.ToInt64(tag[2..], 16);
            string block;
            if (FirstAnswer.Remove(n, out var once))
                block = once;
            else if (n <= Finalized + 50 && Blocks.TryGetValue(n, out var saved))
                block = saved;
            else
            {
                var made = JsonNode.Parse(Saved[26624785])!;
                made["number"] = "0x" + n.ToString("x");
                made["timestamp"] = "0x" + (1797206387 + 12 * (n - 26624785)).ToString("x");
                made["hash"] = "0x" + new string('0', 64);
                block = made.ToJsonString();
            }
            var reply = $"{{\"jsonrpc\":\"2.0\",\"id\":1,\"result\":{block}}}";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(reply, Encoding.UTF8, "application/json") };
        }
    }

    static (Ethereum Ethereum, FakeProvider First, FakeProvider Second) Fake()
    {
        var first = new FakeProvider();
        var second = new FakeProvider();
        var http = new HttpClient(new DrandTests.ByHost(new() { ["first.test"] = first, ["second.test"] = second }));
        return (new Ethereum(http, "https://first.test", "https://second.test"), first, second);
    }

    static async Task<string> Fails(Ethereum ethereum, DateTimeOffset time) =>
        (await Assert.ThrowsAsync<SeedSourceException>(() => ethereum.GetAtOrAfterAsync(time))).Message;

    // ------------------------------------------------------- hashing

    [Theory]
    [InlineData("", "c5d2460186f7233c927e7db2dcc703c0e500b653ca82273b7bfad8045d85a470")]
    [InlineData("abc", "4e03657aea45a94fc7d47ba826c8d667c0d1e6e33a64a036ec44f58fa12d6c45")]
    public void Keccak256_matches_known_values(string input, string hash)
    {
        Assert.Equal(hash, Convert.ToHexStringLower(Keccak.Hash256(Encoding.ASCII.GetBytes(input))));
    }

    [Fact]
    public void Rlp_encodes_as_Ethereum_defines()
    {
        Assert.Equal(new byte[] { 0x83, (byte)'d', (byte)'o', (byte)'g' }, Rlp.Item(Encoding.ASCII.GetBytes("dog")));
        Assert.Equal(new byte[] { 0x0f }, Rlp.Item(new byte[] { 0x0f }));
        Assert.Equal(new byte[] { 0x80 }, Rlp.Item(Array.Empty<byte>()));
        Assert.Equal(new byte[] { 0xc0 }, Rlp.List(Array.Empty<byte[]>()));
        Assert.Equal(new byte[] { 0xb8, 56 }, Rlp.Item(new byte[56])[..2]);
    }

    // Headers are over 500 bytes, so this also checks Keccak-256 on inputs
    // longer than its 136-byte block.
    [Fact]
    public void Real_headers_hash_to_their_block_hashes()
    {
        foreach (var n in Saved.Keys)
        {
            var h = Header(n);
            Assert.Equal(h.GivenHash, h.ComputeHash());
        }
    }

    [Fact]
    public void A_changed_header_does_not_hash_to_its_block_hash()
    {
        var json = JsonNode.Parse(Saved[Block])!;
        json["mixHash"] = "0x" + new string('1', 64);
        var h = EthereumHeader.Parse(JsonDocument.Parse(json.ToJsonString()).RootElement);
        Assert.NotEqual(h.GivenHash, h.ComputeHash());
    }

    [Fact]
    public void A_header_with_an_unknown_field_is_refused()
    {
        var json = JsonNode.Parse(Saved[Block])!;
        json["newField"] = "0x01";
        var e = Assert.Throws<SeedSourceException>(() => EthereumHeader.Parse(JsonDocument.Parse(json.ToJsonString()).RootElement));
        Assert.Contains("needs updating", e.Message);
    }

    // ------------------------------------------------------- the rule

    [Fact]
    public async Task Gives_the_value_after_the_first_block_at_or_after_the_time()
    {
        var r = await Fake().Ethereum.GetAtOrAfterAsync(Midnight);
        Assert.Equal(Block, r.Block.Number);
        Assert.Equal(Block - 1, r.Previous.Number);
        Assert.Equal(Block + 1, r.Next.Number);
        Assert.Equal(Value, r.Value);
        Assert.Equal(new[] { "first.test", "second.test" }, r.Providers);
    }

    [Fact]
    public async Task A_block_exactly_at_the_time_counts()
    {
        var r = await Fake().Ethereum.GetAtOrAfterAsync(DateTimeOffset.FromUnixTimeSeconds(1797206411)); // block 26624787
        Assert.Equal(Block, r.Block.Number);
        r = await Fake().Ethereum.GetAtOrAfterAsync(DateTimeOffset.FromUnixTimeSeconds(1797206412));
        Assert.Equal(Block + 1, r.Block.Number);
    }

    [Fact]
    public async Task Works_with_any_time_zone()
    {
        var r = await Fake().Ethereum.GetAtOrAfterAsync(new DateTimeOffset(2026, 12, 14, 11, 0, 0, TimeSpan.FromHours(11)));
        Assert.Equal(Value, r.Value);
    }

    [Fact]
    public async Task Waits_until_the_next_block_is_finalized()
    {
        var (ethereum, first, _) = Fake();
        first.Finalized = Block;
        Assert.Contains("isn't finalized yet", await Fails(ethereum, Midnight));
        first.Finalized = Block - 5;
        Assert.Contains("hasn't finalized", await Fails(ethereum, Midnight));
    }

    [Fact]
    public async Task A_second_provider_that_is_behind_is_refused()
    {
        var (ethereum, _, second) = Fake();
        second.Finalized = Block;
        Assert.Contains("second.test hasn't finalized", await Fails(ethereum, Midnight));
    }

    [Fact]
    public async Task A_changed_block_is_refused()
    {
        var (ethereum, first, _) = Fake();
        var json = JsonNode.Parse(Saved[Block + 1])!;
        json["mixHash"] = "0x" + new string('1', 64);
        first.Blocks[Block + 1] = json.ToJsonString();
        Assert.Contains("don't give its hash", await Fails(ethereum, Midnight));
    }

    [Fact]
    public async Task Blocks_that_do_not_link_are_refused()
    {
        var (ethereum, first, _) = Fake();
        first.Blocks[Block + 1] = Saved[Block + 2];   // real, but from elsewhere
        var e = await Fails(ethereum, Midnight);
        Assert.True(e.Contains("don't link") || e.Contains("isn't"), e);
    }

    [Fact]
    public async Task A_provider_that_changes_its_answers_during_the_search_is_caught()
    {
        // During the search, block 26624787 seems to be before midnight, so the
        // search settles on the next block. The real 26624787 is after midnight.
        var (ethereum, first, _) = Fake();
        var json = JsonNode.Parse(Saved[Block])!;
        json["timestamp"] = "0x" + (1797206411 - 30).ToString("x");
        first.FirstAnswer[Block] = json.ToJsonString();
        Assert.Contains("isn't the first at or after", await Fails(ethereum, Midnight));
    }

    [Fact]
    public async Task Providers_that_disagree_are_refused()
    {
        var (ethereum, _, second) = Fake();
        var json = JsonNode.Parse(Saved[Block])!;
        json["hash"] = "0x" + new string('2', 64);
        second.Blocks[Block] = json.ToJsonString();
        Assert.Contains("disagree about Ethereum block 26624787", await Fails(ethereum, Midnight));
    }

    // Talks to the real providers, so it only runs when asked.
    [Fact(Explicit = true)]
    public async Task The_real_providers_give_the_saved_value()
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("VerifiableDraw-tests");
        var r = await new Ethereum(http).GetAtOrAfterAsync(Midnight);
        Assert.Equal(Value, r.Value);
    }
}
