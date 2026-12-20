using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using VerifiableDraw.Sources;
using YamlDotNet.RepresentationModel;

namespace VerifiableDraw.Tests;

// Tests for NIST's window, combining the sources into the seed, the
// evidence in the draw result, and drawing with the seed sources.
// They use the saved NIST pulses and Bitcoin headers, and fake servers.
public class SharedSeedTests
{
    // ------------------------------------------------ the fake NIST server

    static string Nist(string file) => File.ReadAllText(Path.Combine(TestFiles.TestData, "nist", file));
    internal static readonly string P40 = Nist("pulse-2062982.json"); // 2026-12-14T09:40:00Z
    internal static readonly string P41 = Nist("pulse-2062983.json"); // 09:41
    internal static readonly string P42 = Nist("pulse-2062984.json"); // 09:42
    static readonly string Pem = Nist("certificate.pem");
    static DateTimeOffset T(string hhmmss) => DateTimeOffset.Parse($"2026-12-14T{hhmmss}Z");
    const string Value42 = "4811afffa9f593cfd8bdc510772830824db5dd7d2d2d91b26854d1e7798dd33802ea71c3325b8a08b22026534d4dd8a3ac3087c619788ce68cb6654153cead84";

    // The 09:41 pulse with its signature changed, so it isn't valid. The
    // next pulse still links to it, because its output value is unchanged.
    internal static string Broken41()
    {
        string sig = NistPulse.Parse(P41).SignatureValue;
        return P41.Replace(sig, (sig[0] == '0' ? "1" : "0") + sig[1..]);
    }

    // Answers like NIST's beacon, from a list of pulses.
    internal class FakeNist(params string[] pulses) : HttpMessageHandler
    {
        readonly List<NistPulse> list = pulses.Select(NistPulse.Parse).OrderBy(p => p.TimeStamp).ToList();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var parts = request.RequestUri!.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
            // .../beacon/2.0/pulse/time/[next|previous/]{ms}, or .../certificate/{id}
            string? body = null;
            if (parts[^2] == "certificate")
                body = Pem;
            else
            {
                var t = DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(parts[^1]));
                NistPulse? p = parts[^2] switch
                {
                    "next" => list.FirstOrDefault(x => x.TimeStamp > t),
                    "previous" => list.LastOrDefault(x => x.TimeStamp < t),
                    _ => list.FirstOrDefault(x => x.TimeStamp >= t),
                };
                body = p?.Json;
            }
            return Task.FromResult(body == null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }
    }

    static NistBeacon Beacon(params string[] pulses) =>
        new(new HttpClient(new FakeNist(pulses)), NistBeacon.DefaultBaseUrl, (_, _) => null);

    internal static readonly DateTimeOffset Later = DateTimeOffset.Parse("2027-01-01T00:00:00Z");

    // ------------------------------------------------------ NIST's window

    [Fact]
    public async Task NIST_uses_the_first_pulse_in_the_window()
    {
        var r = await Beacon(P40, P41, P42).GetForWindowAsync(T("09:41:30"), TimeSpan.FromMinutes(15), Later);
        Assert.Equal(Value42, r.Value);
        Assert.Equal(2062983UL, r.Previous.PulseIndex);
        Assert.Empty(r.Skipped);
        Assert.Null(r.LeftOutReason);
    }

    [Fact]
    public async Task NIST_skips_an_invalid_pulse_and_uses_the_next_in_the_window()
    {
        var r = await Beacon(P40, Broken41(), P42).GetForWindowAsync(T("09:40:30"), TimeSpan.FromMinutes(15), Later);
        Assert.Equal(Value42, r.Value);
        var skipped = Assert.Single(r.Skipped);
        Assert.Equal(2062983UL, skipped.Pulse.PulseIndex);
        Assert.Contains("output value", skipped.Reason);
    }

    [Fact]
    public async Task NIST_is_left_out_when_no_valid_pulse_is_in_the_window()
    {
        var r = await Beacon(P40, Broken41(), P42).GetForWindowAsync(T("09:40:30"), TimeSpan.FromMinutes(1), Later);
        Assert.Null(r.Value);
        Assert.Single(r.Skipped);
        Assert.Equal(2062984UL, r.AfterWindow.PulseIndex);
        Assert.Contains("no valid pulse", r.LeftOutReason);
    }

    [Fact]
    public async Task NIST_is_left_out_when_its_first_pulse_is_after_the_window()
    {
        var r = await Beacon(P40, P41, P42).GetForWindowAsync(T("09:41:30"), TimeSpan.FromSeconds(20), Later);
        Assert.Null(r.Value);
        Assert.Empty(r.Skipped);
        Assert.Contains("the first after 2026-12-14T09:41:30Z is at 2026-12-14T09:42:00Z", r.LeftOutReason);
    }

    [Fact]
    public async Task While_the_window_is_open_a_missing_pulse_means_wait()
    {
        // 09:41 is invalid and 09:42 isn't published yet; it's 09:43.
        var beacon = Beacon(P40, Broken41());
        var e = await Assert.ThrowsAsync<NistNotYetException>(() =>
            beacon.GetForWindowAsync(T("09:40:30"), TimeSpan.FromMinutes(15), T("09:43:00")));
        Assert.Contains("Try again after 2026-12-14T09:56:30Z", e.Message);
    }

    [Fact]
    public async Task Once_the_window_is_over_a_missing_pulse_means_left_out()
    {
        var r = await Beacon(P40, Broken41()).GetForWindowAsync(T("09:40:30"), TimeSpan.FromMinutes(15), Later);
        Assert.Null(r.Value);
        Assert.Contains("nothing after", r.LeftOutReason);
    }

    [Fact]
    public async Task No_pulse_at_all_means_wait_then_left_out()
    {
        var beacon = Beacon(P40);
        await Assert.ThrowsAsync<NistNotYetException>(() =>
            beacon.GetForWindowAsync(T("09:41:30"), TimeSpan.FromMinutes(15), T("09:50:00")));
        var r = await beacon.GetForWindowAsync(T("09:41:30"), TimeSpan.FromMinutes(15), Later);
        Assert.Null(r.Value);
        Assert.Contains("published no pulse", r.LeftOutReason);
    }

    [Fact]
    public async Task A_broken_chain_still_stops_everything()
    {
        // A pulse that doesn't link to the invalid one before it is not
        // skipped: it means NIST's records can't be trusted.
        var broken42 = P42.Replace(NistPulse.Parse(P41).OutputValue, new string('A', 128));
        await Assert.ThrowsAsync<SeedSourceException>(() =>
            Beacon(P40, Broken41(), broken42).GetForWindowAsync(T("09:40:30"), TimeSpan.FromMinutes(15), Later));
    }

    // ---------------------------------------------------- combining

    static SeedSourceSpec NistAt(string time, int window = 15)
    {
        Assert.True(SeedSourceSpec.TryParseTime(time, out var t));
        return SeedSourceSpec.Nist(time, t, window);
    }

    static SeedSourceSpec Bitcoin(int height) => SeedSourceSpec.Bitcoin(height);

    [Fact]
    public void The_shared_seed_is_the_SHA256_of_the_documented_text()
    {
        var seed = new SharedSeed(new()
        {
            new(NistAt("2026-12-14T20:41:30+11:00"), "ab12", null),
            new(Bitcoin(980062), "cd34", null),
            new(NistAt("2026-12-14T09:00:00Z", 60), null, "late"),
        });
        const string text = "VerifiableDraw seed v1\n"
            + "nist 2026-12-14T20:41:30+11:00 15 ab12\n"
            + "bitcoin 980062 cd34\n"
            + "nist 2026-12-14T09:00:00Z 60 none";
        Assert.Equal(text, seed.HashedText);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text))), seed.Combined);
    }

    [Fact]
    public void The_order_of_the_sources_matters()
    {
        var a = new SourceOutcome(NistAt("2026-12-14T00:00:00Z"), "aa", null);
        var b = new SourceOutcome(Bitcoin(980062), "bb", null);
        Assert.NotEqual(new SharedSeed(new() { a, b }).Combined, new SharedSeed(new() { b, a }).Combined);
    }

    [Fact]
    public void A_seed_needs_at_least_one_source_used()
    {
        var e = Assert.Throws<SeedSourceException>(() => new SharedSeed(new()
        {
            new(NistAt("2026-12-14T00:00:00Z"), null, "NIST was down."),
        }));
        Assert.Contains("Every seed source was left out", e.Message);
        Assert.Contains("NIST was down.", e.Message);
    }

    // Every source, from fake servers at the real addresses.
    internal static HttpClient Internet() => Internet(P40, P41, P42);

    internal static HttpClient Internet(params string[] nistPulses) => new(new DrandTests.ByHost(new()
    {
        ["beacon.nist.gov"] = new FakeNist(nistPulses),
        ["blockstream.info"] = new BitcoinBlockTests.FakeProvider { Base = BitcoinBlock.BlockstreamUrl },
        ["mempool.space"] = new BitcoinBlockTests.FakeProvider { Base = BitcoinBlock.MempoolUrl },
        ["api.drand.sh"] = new DrandTests.FakeRelay(),
        ["ethereum-rpc.publicnode.com"] = new EthereumTests.FakeProvider(),
        ["eth-pokt.nodies.app"] = new EthereumTests.FakeProvider(),
    }));

    const string BitcoinHash = "00000000000000000001ac89b413695edaf77578e568307c08bdb833ac237243";

    [Fact]
    public async Task Both_sources_together()
    {
        var http = Internet();
        var seed = await SharedSeed.GetAsync(new()
            {
                NistAt("2026-12-14T20:41:30+11:00"),
                Bitcoin(980062),
                NistAt("2026-12-20T00:00:00Z"),  // no pulse published: left out
            },
            new NistBeacon(http, NistBeacon.DefaultBaseUrl, (_, _) => null), new BitcoinBlock(http), Later);
        Assert.Equal(new[] { Value42, BitcoinHash, null }, seed.Sources.Select(s => s.Value));
        Assert.Contains("published no pulse", seed.Sources[2].LeftOutReason);
        Assert.Equal($"VerifiableDraw seed v1\nnist 2026-12-14T20:41:30+11:00 15 {Value42}\n"
            + $"bitcoin 980062 {BitcoinHash}\nnist 2026-12-20T00:00:00Z 15 none", seed.HashedText);
    }

    // --------------------------------------- publishing and drawing

    internal const string Draws =
        "draws:\n"
        + "  Altona District:\n    - BRYCE, Andrew (Liberal)\n    - HENNESSY, Jill (Labor)\n    - JONES, Sam\n"
        + "  Test Region, groups:\n    note: A note.\n    entries:\n      - Group A\n      - Group B\n";

    internal static string Request(string seedLines) =>
        "election: Test Election\nprepared_from: Test data\nseed:\n" + seedLines + Draws;

    // Every source, at times the saved pulses, headers, rounds and blocks answer for.
    internal const string AllSources =
        "  nist: 2026-12-14 20:42\n  bitcoin: 980062\n  drand: 2026-12-14 11:00\n  ethereum: 2026-12-14 11:00\n";

    const string DrandValue = "dabd2c1536ab5ad28df47ab24c139eb5eaad64de4b4bff2e1a4fd5620c7868f6";
    const string EthereumValue = "f498137e5af2b4cd2c21d18a8bce1b7f299178a7c5835f895fc9b6e4c5017b50";

    internal static (int Exit, string Output, string Errors) Run(HttpClient http, Func<DateTimeOffset> clock, params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        int exit = Cli.Run(args, output, errors, "test", http, clock);
        return (exit, output.ToString(), errors.ToString());
    }

    static (int Exit, string Output, string Errors) Run(params string[] args) => Run(Internet(), () => Later, args);

    // Publishes a request with these seed sources, and draws it with the
    // fake servers. Returns the published draw file, the draw result, and
    // what draw printed.
    internal static (string Published, string Result, string Output) PublishAndDraw(string seedLines, HttpClient? http = null,
                                                                                 Func<string, string>? edit = null,
                                                                                 params string[] drawOptions)
    {
        var dir = TestFiles.TempDir();
        try
        {
            var request = Path.Combine(dir, "test.yaml");
            File.WriteAllText(request, Request(seedLines));
            var (exit, output, errors) = Run(Internet(), () => Later, "publish", request);
            Assert.True(exit == 0, output + errors);
            if (edit != null)
            {
                string published = Path.Combine(dir, "test.draw.yaml");
                File.WriteAllText(published, edit(File.ReadAllText(published)));
            }
            (exit, output, errors) = Run(http ?? Internet(), () => Later,
                new[] { "draw", Path.Combine(dir, "test.draw.yaml") }.Concat(drawOptions).ToArray());
            Assert.True(exit == 0, output + errors);
            return (File.ReadAllText(Path.Combine(dir, "test.draw.yaml")), File.ReadAllText(Path.Combine(dir, "test.result.yaml")), output);
        }
        finally { Directory.Delete(dir, true); }
    }

    static YamlMappingNode Yaml(string text)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(text));
        return (YamlMappingNode)stream.Documents.Single().RootNode;
    }

    static YamlNode At(YamlNode node, params object[] path)
    {
        foreach (var step in path)
            node = step is int i ? ((YamlSequenceNode)node).Children[i] : ((YamlMappingNode)node).Children[new YamlScalarNode((string)step)];
        return node;
    }

    static string S(YamlNode node, params object[] path) => ((YamlScalarNode)At(node, path)).Value!;

    [Fact]
    public void The_result_records_the_seed_and_its_sources()
    {
        // No pulse is published after this time: NIST is left out.
        var (_, result, output) = PublishAndDraw("  nist: 2026-12-20 11:00\n  bitcoin: 980062\n");
        var root = Yaml(result);
        string hashed = S(root, "seed", "hashed_text");
        Assert.Equal($"VerifiableDraw seed v1\nnist 2026-12-20T11:00:00+11:00 15 none\nbitcoin 980062 {BitcoinHash}", hashed);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(hashed))), S(root, "seed", "combined"));
        var sources = (YamlSequenceNode)At(root, "seed", "sources");
        Assert.Equal(2, sources.Children.Count);
        Assert.Equal("nist", S(sources, 0, "source"));
        Assert.Equal("false", S(sources, 0, "used"));
        Assert.Contains("published no pulse", S(sources, 0, "left_out"));
        Assert.Equal(BitcoinHash, S(sources, 1, "value"));
        Assert.Equal("980062", S(sources, 1, "height"));
        Assert.Equal("980062", S(sources, 1, "evidence", "block", "height"));
        Assert.Equal("2", S(sources, 1, "evidence", "blocks_on_top"));
        Assert.Contains("Seed: nist at 2026-12-20T11:00:00+11:00: left out.", output);
        Assert.Contains($"Seed: combined, {S(root, "seed", "combined")}", output);
    }

    [Fact]
    public void Each_draw_in_the_result_is_drawn_from_the_seed_and_its_draw_seed()
    {
        var (_, result, _) = PublishAndDraw(AllSources);
        var root = Yaml(result);
        string seed = S(root, "seed", "combined");
        var draws = (YamlMappingNode)At(root, "draws");
        Assert.Equal(new[] { "Altona District", "Test Region, groups" }, draws.Children.Keys.Select(k => ((YamlScalarNode)k).Value));
        foreach (var (key, draw) in draws.Children)
        {
            string name = ((YamlScalarNode)key).Value!;
            Assert.Equal(Draw.DrawSeed(name), S(draw, "draw_seed"));
            byte[] own = Draw.SeedFor(seed, Draw.DrawSeed(name));
            Assert.Equal(Convert.ToHexStringLower(own), S(draw, "seed"));
            var order = ((YamlSequenceNode)At(draw, "order")).Children;
            var entries = name == "Altona District"
                ? new List<string> { "BRYCE, Andrew (Liberal)", "HENNESSY, Jill (Labor)", "JONES, Sam" }
                : new List<string> { "Group A", "Group B" };
            Assert.Equal(Draw.Order(entries, own), order.Select(o => S(o, "entry")));
            Assert.Equal(Enumerable.Range(1, entries.Count).Select(i => i.ToString()), order.Select(o => S(o, "position")));
        }
        Assert.DoesNotContain("note", result);
        Assert.DoesNotContain("prepared_from", result);
    }

    // The evidence must be enough to check NIST's pulse without NIST:
    // rebuild the pulse from the draw result, then check its output value
    // and signature with the certificate from the draw result.
    [Fact]
    public void NIST_evidence_in_the_result_is_enough_to_check_the_pulse()
    {
        var (_, result, _) = PublishAndDraw("  nist: 2026-12-14 20:42\n");
        var nist = At(Yaml(result), "seed", "sources", 0, "evidence");
        var p = (YamlMappingNode)At(nist, "pulse");
        string Field(string key) => S(p, key);
        long Number(string key) => long.Parse(S(p, key));
        var json = JsonSerializer.Serialize(new
        {
            pulse = new
            {
                uri = Field("uri"), version = Field("version"), cipherSuite = Number("cipher_suite"), period = Number("period"),
                certificateId = Field("certificate_id"), chainIndex = Number("chain_index"), pulseIndex = Number("pulse_index"),
                timeStamp = Field("time_stamp"), localRandomValue = Field("local_random_value"),
                external = new { sourceId = S(p, "external", "source_id"), statusCode = long.Parse(S(p, "external", "status_code")), value = S(p, "external", "value") },
                listValues = ((YamlSequenceNode)At(p, "list_values")).Children
                    .Select(v => new { uri = S(v, "uri"), type = S(v, "type"), value = S(v, "value") }).ToArray(),
                precommitmentValue = Field("precommitment_value"), statusCode = Number("status_code"),
                signatureValue = Field("signature_value"), outputValue = Field("output_value"),
            },
        });
        var pulse = NistPulse.Parse(json);
        var certificate = X509CertificateLoader.LoadCertificate(
            X509Certificate2.CreateFromPem(S(nist, "certificates", 0, "pem")).RawData);
        Assert.True(pulse.OutputValueIsCorrect());
        Assert.True(pulse.CertificateIdMatches(certificate));
        Assert.True(pulse.SignatureIsValid(certificate));
        Assert.Equal(Value42, pulse.OutputValue.ToLowerInvariant());
    }

    // And enough to check the Bitcoin block without any provider.
    [Fact]
    public void Bitcoin_evidence_in_the_result_is_enough_to_check_the_block()
    {
        var (_, result, _) = PublishAndDraw("  bitcoin: 980062\n");
        var b = At(Yaml(result), "seed", "sources", 0, "evidence");
        var headers = ((YamlSequenceNode)At(b, "headers")).Children
            .Select(h => BitcoinHeader.Parse(int.Parse(S(h, "height")), S(h, "header"))).ToList();
        BitcoinBlock.CheckChain(headers);
        int height = int.Parse(S(b, "block", "height"));
        Assert.Equal(BitcoinHash, headers.Single(h => h.Height == height).Hash);
        Assert.Equal(new[] { height - 1, height, height + 1, height + 2 }, headers.Select(h => h.Height));
    }

    [Fact]
    public void Draw_with_all_four_sources()
    {
        var (_, result, _) = PublishAndDraw(AllSources);
        var root = Yaml(result);
        Assert.Equal("VerifiableDraw seed v1\n"
            + $"nist 2026-12-14T20:42:00+11:00 15 {Value42}\n"
            + $"bitcoin 980062 {BitcoinHash}\n"
            + $"drand 2026-12-14T11:00:00+11:00 {DrandValue}\n"
            + $"ethereum 2026-12-14T11:00:00+11:00 {EthereumValue}",
            S(root, "seed", "hashed_text"));

        // drand's evidence is enough to check its value without drand.
        var d = At(root, "seed", "sources", 2, "evidence");
        Assert.Equal("34801012", S(d, "round"));
        Assert.Null(Drand.Problem(ulong.Parse(S(d, "round")), S(d, "signature"), S(d, "randomness")));
        Assert.Equal(Drand.PublicKey, S(d, "public_key"));

        // Ethereum's evidence is enough to check its value without any provider:
        // each header gives its hash, they link, and the value is the next block's prevRandao.
        var e = At(root, "seed", "sources", 3, "evidence");
        var headers = new[] { "previous", "block", "next" }.Select(name =>
        {
            var fields = ((YamlMappingNode)At(e, name, "header")).Children
                .Select(kv => (((YamlScalarNode)kv.Key).Value!, ((YamlScalarNode)kv.Value).Value!)).ToList();
            var header = EthereumHeader.FromFields(fields);
            Assert.Equal(S(e, name, "hash"), header.ComputeHash());
            return header;
        }).ToList();
        Assert.Equal(headers[0].ComputeHash(), headers[1].ParentHash);
        Assert.Equal(headers[1].ComputeHash(), headers[2].ParentHash);
        Assert.Equal(EthereumValue, headers[2].PrevRandao);
    }

    [Fact]
    public void Draw_waits_when_a_source_is_not_ready()
    {
        var dir = TestFiles.TempDir();
        try
        {
            var request = Path.Combine(dir, "test.yaml");
            File.WriteAllText(request, Request("  nist: 2030-01-01 11:00\n"));
            Assert.Equal(0, Run("publish", request).Exit);
            var (exit, _, errors) = Run(Internet(), () => DateTimeOffset.Parse("2030-01-01T00:05:00Z"),
                "draw", Path.Combine(dir, "test.draw.yaml"));
            Assert.Equal(1, exit);
            Assert.Contains("Can't draw yet", errors);
            Assert.False(File.Exists(Path.Combine(dir, "test.result.yaml")));
        }
        finally { Directory.Delete(dir, true); }
    }

    // ------------------------------------------------------------ check

    static (int Exit, string Output, string Errors) Check(string seedLines, HttpClient? http = null)
    {
        var path = TestFiles.TempFile(Request(seedLines));
        try { return Run(http ?? Internet(), () => Later, "check", path); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Check_lists_the_sources_and_warns_about_past_times()
    {
        var (exit, output, _) = Check("  nist: 2026-12-14 20:42\n  nist_window_minutes: 30\n  bitcoin: 980062\n");
        Assert.Equal(0, exit);
        Assert.Contains("Seed: nist at 2026-12-14T20:42:00+11:00 (Melbourne time 2026-12-14 20:42), window 30 minutes", output);
        Assert.Contains("Seed: bitcoin block 980062, once 2 blocks are on top of it", output);
        Assert.Contains("already passed", output);
        Assert.Contains("block 980062 has already been mined (the newest block is 980069)", output);
    }

    [Fact]
    public void Check_has_no_warning_for_future_times_and_blocks()
    {
        var (exit, output, _) = Check("  bitcoin: 990000\n  drand: 2027-03-01 12:00\n");
        Assert.Equal(0, exit);
        Assert.Contains("Seed: bitcoin block 990000", output);
        Assert.Contains("Seed: drand at 2027-03-01T12:00:00+11:00 (Melbourne time 2027-03-01 12:00)", output);
        Assert.DoesNotContain("Warning", output);
    }

    // Nothing answers; the check still passes, without the warning.
    class Offline : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            throw new HttpRequestException("no network");
    }

    [Fact]
    public void Check_passes_offline_and_leaves_out_the_bitcoin_warning()
    {
        var (exit, output, _) = Check("  bitcoin: 980062\n", new HttpClient(new Offline()));
        Assert.Equal(0, exit);
        Assert.Contains("Seed: bitcoin block 980062", output);
        Assert.DoesNotContain("Warning", output);
    }
}
