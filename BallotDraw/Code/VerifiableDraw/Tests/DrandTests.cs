using System.Net;
using VerifiableDraw.Sources;

namespace VerifiableDraw.Tests;

// Tests for the drand module, using two real quicknet rounds saved in
// TestData/drand, and fake relays, so they don't need the internet.
public class DrandTests
{
    static string Saved(ulong round) => File.ReadAllText(Path.Combine(TestFiles.TestData, "drand", $"round-{round}.json"));

    const ulong Round = 34801012;  // due at 2026-12-14T00:00:00Z
    const string Value = "dabd2c1536ab5ad28df47ab24c139eb5eaad64de4b4bff2e1a4fd5620c7868f6";
    static readonly DateTimeOffset Midnight = DateTimeOffset.Parse("2026-12-14T00:00:00Z");
    static readonly DateTimeOffset Later = DateTimeOffset.Parse("2027-01-01T00:00:00Z");

    static (string Signature, string Randomness) Fields(ulong round)
    {
        var parts = System.Text.Json.JsonDocument.Parse(Saved(round)).RootElement;
        return (parts.GetProperty("signature").GetString()!, parts.GetProperty("randomness").GetString()!);
    }

    // A fake relay. It serves the saved rounds, or what it's told to.
    internal class FakeRelay : HttpMessageHandler
    {
        public Dictionary<ulong, string> Rounds = new() { [Round] = Saved(Round), [Round + 1] = Saved(Round + 1) };
        public bool Down;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            if (Down)
                throw new HttpRequestException("no route to host");
            ulong round = ulong.Parse(request.RequestUri!.Segments[^1]);
            return Task.FromResult(Rounds.TryGetValue(round, out var body)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    static Drand Relay(FakeRelay relay) => new(new HttpClient(relay), "https://relay.test");

    // ------------------------------------------------------ rounds and times

    [Fact]
    public void Rounds_come_every_3_seconds_from_genesis()
    {
        Assert.Equal(1UL, Drand.RoundAt(DateTimeOffset.FromUnixTimeSeconds(Drand.GenesisTime)));
        Assert.Equal(1UL, Drand.RoundAt(DateTimeOffset.FromUnixTimeSeconds(0)));
        Assert.Equal(2UL, Drand.RoundAt(DateTimeOffset.FromUnixTimeSeconds(Drand.GenesisTime + 1)));
        Assert.Equal(Round, Drand.RoundAt(Midnight));
        Assert.Equal(Round + 1, Drand.RoundAt(Midnight.AddMilliseconds(1)));
        Assert.Equal(Midnight, Drand.TimeOf(Round));
    }

    [Fact]
    public void Works_with_any_time_zone()
    {
        Assert.Equal(Round, Drand.RoundAt(new DateTimeOffset(2026, 12, 14, 11, 0, 0, TimeSpan.FromHours(11))));
    }

    // ------------------------------------------------------- the checks

    [Fact]
    public void Real_rounds_are_valid()
    {
        foreach (var round in new[] { Round, Round + 1 })
        {
            var (signature, randomness) = Fields(round);
            Assert.Null(Drand.Problem(round, signature, randomness));
        }
    }

    [Fact]
    public void A_signature_for_a_different_round_is_not_valid()
    {
        var (signature, randomness) = Fields(Round);
        Assert.Contains("signature isn't valid", Drand.Problem(Round + 1, signature, randomness));
    }

    [Fact]
    public void A_changed_signature_is_not_valid()
    {
        var (signature, randomness) = Fields(Round);
        string changed = signature[..10] + (signature[10] == '0' ? '1' : '0') + signature[11..];
        Assert.NotNull(Drand.Problem(Round, changed, randomness));
    }

    [Fact]
    public void Randomness_must_be_the_SHA256_of_the_signature()
    {
        var (signature, _) = Fields(Round);
        Assert.Contains("isn't the SHA-256", Drand.Problem(Round, signature, new string('a', 64)));
    }

    // ------------------------------------------------------- getting a round

    [Fact]
    public async Task Gets_the_round_for_a_time()
    {
        var result = await Relay(new FakeRelay()).GetRoundAtOrAfterAsync(Midnight, Later);
        Assert.Equal(Round, result.Round);
        Assert.Equal(Value, result.Randomness);
        Assert.Equal(Midnight, result.Time);
        Assert.Equal("relay.test", result.Relay);
    }

    [Fact]
    public async Task A_round_not_due_yet_is_reported()
    {
        var e = await Assert.ThrowsAsync<SeedSourceException>(() =>
            Relay(new FakeRelay()).GetRoundAtOrAfterAsync(Midnight, Midnight.AddSeconds(-1)));
        Assert.Contains("not out yet", e.Message);
    }

    [Fact]
    public async Task A_round_the_relay_does_not_have_yet_is_reported()
    {
        var e = await Assert.ThrowsAsync<SeedSourceException>(() =>
            Relay(new FakeRelay()).GetRoundAtOrAfterAsync(Midnight.AddSeconds(30), Later));
        Assert.Contains("doesn't have round", e.Message);
    }

    [Fact]
    public async Task Another_relay_is_used_if_one_is_down()
    {
        var down = new FakeRelay { Down = true };
        var up = new FakeRelay();
        var http = new HttpClient(new ByHost(new() { ["down.test"] = down, ["up.test"] = up }));
        var result = await new Drand(http, "https://down.test", "https://up.test").GetRoundAtOrAfterAsync(Midnight, Later);
        Assert.Equal(Value, result.Randomness);
        Assert.Equal("up.test", result.Relay);
    }

    [Fact]
    public async Task A_relay_with_a_forged_value_is_refused()
    {
        var relay = new FakeRelay();
        relay.Rounds[Round] = Saved(Round).Replace(Value, new string('b', 64));
        var e = await Assert.ThrowsAsync<SeedSourceException>(() => Relay(relay).GetRoundAtOrAfterAsync(Midnight, Later));
        Assert.Contains("isn't valid", e.Message);
    }

    [Fact]
    public async Task A_relay_giving_the_wrong_round_is_refused()
    {
        var relay = new FakeRelay();
        relay.Rounds[Round] = Saved(Round + 1);
        var e = await Assert.ThrowsAsync<SeedSourceException>(() => Relay(relay).GetRoundAtOrAfterAsync(Midnight, Later));
        Assert.Contains("when asked for round", e.Message);
    }

    // Sends each request to a handler chosen by its host.
    internal class ByHost(Dictionary<string, HttpMessageHandler> handlers) : HttpMessageHandler
    {
        readonly Dictionary<string, HttpMessageInvoker> invokers =
            handlers.ToDictionary(h => h.Key, h => new HttpMessageInvoker(h.Value));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            invokers[request.RequestUri!.Host].SendAsync(request, token);
    }

    // Talks to the real drand relays, so it only runs when asked.
    [Fact(Explicit = true)]
    public async Task The_real_relays_give_the_saved_round()
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("VerifiableDraw-tests");
        var result = await new Drand(http).GetRoundAtOrAfterAsync(Midnight, DateTimeOffset.UtcNow);
        Assert.Equal(Value, result.Randomness);
    }
}
