using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using VerifiableDraw.Sources;
using YamlDotNet.RepresentationModel;

namespace VerifiableDraw.Tests;

// Tests for the seed section of the input file, NIST's window, combining
// the sources into the shared seed, and the evidence in the output file.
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

    // ------------------------------------------- the output's evidence

    static async Task<(string Output, SharedSeed Seed)> DrawWithSources()
    {
        var http = Internet();
        var seed = await SharedSeed.GetAsync(new()
            {
                NistAt("2026-12-20T00:00:00Z"),  // left out: no pulse published
                NistAt("2026-12-14T09:41:30Z"),
                Bitcoin(980062),
            },
            new NistBeacon(http, NistBeacon.DefaultBaseUrl, (_, _) => null), new BitcoinBlock(http), Later);
        var input = File.ReadAllBytes(Path.Combine(TestFiles.TestData, "input", "candidates_2018_Altona.yaml"));
        var check = InputCheck.Run(input);
        return (Draw.WriteOutput("in.yaml", check.Sha256, seed.Combined, "test", check.Seats, seed), seed);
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
    public async Task The_output_records_the_seed_and_its_sources()
    {
        var (output, seed) = await DrawWithSources();
        var root = Yaml(output);
        Assert.Equal(seed.Combined, S(root, "draw", "seed", "combined"));
        Assert.Equal(seed.HashedText, S(root, "draw", "seed", "hashed_text"));
        Assert.Equal(seed.Combined,
            Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(S(root, "draw", "seed", "hashed_text")))));
        var sources = (YamlSequenceNode)At(root, "draw", "seed", "sources");
        Assert.Equal(3, sources.Children.Count);
        Assert.Equal("false", S(sources, 0, "used"));
        Assert.Contains("published no pulse", S(sources, 0, "left_out"));
        Assert.Equal(Value42, S(sources, 1, "value"));
        Assert.Equal(BitcoinHash, S(sources, 2, "value"));
        Assert.Equal("980062", S(sources, 2, "height"));
        Assert.Equal("980062", S(sources, 2, "bitcoin", "block", "height"));
        Assert.Equal("2", S(sources, 2, "bitcoin", "blocks_on_top"));
    }

    [Fact]
    public async Task The_ballot_is_the_same_as_drawing_with_the_combined_seed_directly()
    {
        var (output, seed) = await DrawWithSources();
        var check = InputCheck.Run(File.ReadAllBytes(Path.Combine(TestFiles.TestData, "input", "candidates_2018_Altona.yaml")));
        string direct = Draw.WriteOutput("in.yaml", check.Sha256, seed.Combined, "test", check.Seats);
        Assert.Equal(At(Yaml(direct), "assembly").ToString(), At(Yaml(output), "assembly").ToString());
    }

    // The evidence must be enough to check NIST's pulse without NIST:
    // rebuild the pulse from the output file, then check its output value
    // and signature with the certificate from the output file.
    [Fact]
    public async Task NIST_evidence_in_the_output_is_enough_to_check_the_pulse()
    {
        var (output, _) = await DrawWithSources();
        var nist = At(Yaml(output), "draw", "seed", "sources", 1, "nist");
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
    public async Task Bitcoin_evidence_in_the_output_is_enough_to_check_the_block()
    {
        var (output, _) = await DrawWithSources();
        var b = At(Yaml(output), "draw", "seed", "sources", 2, "bitcoin");
        var headers = ((YamlSequenceNode)At(b, "headers")).Children
            .Select(h => BitcoinHeader.Parse(int.Parse(S(h, "height")), S(h, "header"))).ToList();
        BitcoinBlock.CheckChain(headers);
        int height = int.Parse(S(b, "block", "height"));
        Assert.Equal(BitcoinHash, headers.Single(h => h.Height == height).Hash);
        Assert.Equal(new[] { height - 1, height, height + 1, height + 2 }, headers.Select(h => h.Height));
    }

    // -------------------------------------------------- command line

    internal static string InputWithSeed(string seedSection) =>
        TestFiles.TempFile(File.ReadAllText(Path.Combine(TestFiles.TestData, "input", "candidates_2018_Altona.yaml"))
            .Replace("assembly:", seedSection + "assembly:"));

    const string TwoSources =
        "seed:\n  - type: \"nist\"\n    time: \"2026-12-14T20:41:30+11:00\"\n"
        + "  - type: \"nist\"\n    time: \"2026-12-14T09:40:30Z\"\n    window_minutes: 30\n"
        + "  - type: \"bitcoin\"\n    height: 980062\n";

    static (int Exit, string Output, string Errors) Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        int exit = Cli.Run(args, output, errors, "test", Internet(), () => Later);
        return (exit, output.ToString(), errors.ToString());
    }

    [Fact]
    public void Draw_gets_the_seed_from_the_sources_in_the_input_file()
    {
        // NIST's certificate chain is checked against this computer's
        // trusted authorities, as at the pulse's time.
        var path = InputWithSeed(TwoSources);
        try
        {
            var (exit, output, errors) = Run("draw", path);
            Assert.True(exit == 0, errors);
            Assert.Contains($"Seed: nist at 2026-12-14T20:41:30+11:00: used, {Value42}", errors);
            Assert.Contains($"Seed: bitcoin block 980062: used, {BitcoinHash}", errors);
            var root = Yaml(output);
            Assert.Equal($"VerifiableDraw seed v1\nnist 2026-12-14T20:41:30+11:00 15 {Value42}\n"
                + $"nist 2026-12-14T09:40:30Z 30 {NistPulse.Parse(P41).OutputValue.ToLowerInvariant()}\nbitcoin 980062 {BitcoinHash}",
                S(root, "draw", "seed", "hashed_text"));
        }
        finally { File.Delete(path); }
    }

    internal const string AllSources =
        "seed:\n"
        + "  - type: \"nist\"\n    time: \"2026-12-14T20:41:30+11:00\"\n"
        + "  - type: \"bitcoin\"\n    height: 980062\n"
        + "  - type: \"drand\"\n    time: \"2026-12-14T11:00:00+11:00\"\n"
        + "  - type: \"ethereum\"\n    time: \"2026-12-14T00:00:00Z\"\n";

    const string DrandValue = "dabd2c1536ab5ad28df47ab24c139eb5eaad64de4b4bff2e1a4fd5620c7868f6";
    const string EthereumValue = "f498137e5af2b4cd2c21d18a8bce1b7f299178a7c5835f895fc9b6e4c5017b50";

    [Fact]
    public void Draw_with_all_four_sources()
    {
        var path = InputWithSeed(AllSources);
        try
        {
            var (exit, output, errors) = Run("draw", path);
            Assert.True(exit == 0, errors);
            var root = Yaml(output);
            Assert.Equal("VerifiableDraw seed v1\n"
                + $"nist 2026-12-14T20:41:30+11:00 15 {Value42}\n"
                + $"bitcoin 980062 {BitcoinHash}\n"
                + $"drand 2026-12-14T11:00:00+11:00 {DrandValue}\n"
                + $"ethereum 2026-12-14T00:00:00Z {EthereumValue}",
                S(root, "draw", "seed", "hashed_text"));

            // drand's evidence is enough to check its value without drand.
            var d = At(root, "draw", "seed", "sources", 2, "drand");
            Assert.Equal("34801012", S(d, "round"));
            Assert.Null(Drand.Problem(ulong.Parse(S(d, "round")), S(d, "signature"), S(d, "randomness")));
            Assert.Equal(Drand.PublicKey, S(d, "public_key"));

            // Ethereum's evidence is enough to check its value without any provider:
            // each header gives its hash, they link, and the value is the next block's prevRandao.
            var e = At(root, "draw", "seed", "sources", 3, "ethereum");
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
        finally { File.Delete(path); }
    }

    [Fact]
    public void Draw_with_seed_given_directly_ignores_the_sources_and_says_so()
    {
        var path = InputWithSeed(TwoSources);
        try
        {
            var (exit, output, errors) = Run("draw", path, "--seed", TestFiles.TestSeedHex);
            Assert.Equal(0, exit);
            Assert.Contains("weren't used", errors);
            Assert.Contains($"combined: \"{TestFiles.TestSeedHex}\"", output);
            Assert.DoesNotContain("sources:", output);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Draw_needs_a_seed_from_somewhere()
    {
        var (exit, _, errors) = Run("draw", Path.Combine(TestFiles.TestData, "input", "candidates_2018_Altona.yaml"));
        Assert.Equal(1, exit);
        Assert.Contains("names no seed sources", errors);
    }

    [Fact]
    public void Draw_waits_when_a_source_is_not_ready()
    {
        var path = InputWithSeed("seed:\n  - type: \"nist\"\n    time: \"2030-01-01T00:00:00Z\"\n");
        try
        {
            var output = new StringWriter();
            var errors = new StringWriter();
            int exit = Cli.Run(new[] { "draw", path }, output, errors, "test", Internet(),
                () => DateTimeOffset.Parse("2030-01-01T00:05:00Z"));
            Assert.Equal(1, exit);
            Assert.Equal("", output.ToString());
            Assert.Contains("Can't draw yet", errors.ToString());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Check_lists_the_sources_and_warns_about_past_times()
    {
        var path = InputWithSeed(TwoSources);
        try
        {
            var (exit, output, _) = Run("check", path);
            Assert.Equal(0, exit);
            Assert.Contains("Seed: nist at 2026-12-14T20:41:30+11:00, window 15 minutes", output);
            Assert.Contains("Seed: nist at 2026-12-14T09:40:30Z, window 30 minutes", output);
            Assert.Contains("Seed: bitcoin block 980062, once 2 blocks are on top of it", output);
            Assert.Contains("already passed", output);
            Assert.Contains("block 980062 has already been mined (the newest block is 980069)", output);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Check_has_no_bitcoin_warning_for_a_block_not_yet_mined()
    {
        var path = InputWithSeed("seed:\n  - type: \"bitcoin\"\n    height: 990000\n");
        try
        {
            var (exit, output, _) = Run("check", path);
            Assert.Equal(0, exit);
            Assert.Contains("Seed: bitcoin block 990000", output);
            Assert.DoesNotContain("Warning", output);
        }
        finally { File.Delete(path); }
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
        var path = InputWithSeed("seed:\n  - type: \"bitcoin\"\n    height: 980062\n");
        try
        {
            var output = new StringWriter();
            int exit = Cli.Run(new[] { "check", path }, output, new StringWriter(), "test", new HttpClient(new Offline()), () => Later);
            Assert.Equal(0, exit);
            Assert.Contains("Seed: bitcoin block 980062", output.ToString());
            Assert.DoesNotContain("Warning", output.ToString());
        }
        finally { File.Delete(path); }
    }

    // ------------------------------------------- the input file's seed section

    static InputCheck CheckSeed(string seedSection) =>
        InputCheck.Run(Encoding.UTF8.GetBytes(seedSection + "assembly:\n  \"A District\":\n    candidates:\n      - name: \"X\"\n"));

    [Fact]
    public void A_good_seed_section_is_read()
    {
        var check = CheckSeed(TwoSources);
        Assert.True(check.Ok, string.Join("\n", check.Problems));
        Assert.Equal(new[] { "nist", "nist", "bitcoin" }, check.SeedSources.Select(s => s.Type));
        Assert.Equal(new[] { 15, 30 }, check.SeedSources.Take(2).Select(s => s.WindowMinutes));
        Assert.Equal(DateTimeOffset.Parse("2026-12-14T09:41:30Z"), check.SeedSources[0].Time);
        Assert.Equal(980062, check.SeedSources[2].Height);
    }

    [Fact]
    public void A_file_without_a_seed_section_has_no_sources()
    {
        Assert.Null(CheckSeed("").SeedSources);
    }

    [Theory]
    [InlineData("seed: []\n", "at least one source")]
    [InlineData("seed:\n  - type: \"random_org\"\n    time: \"2026-12-14T00:00:00Z\"\n", "isn't a seed source this program knows")]
    [InlineData("seed:\n  - type: \"drand\"\n", "needs a time")]
    [InlineData("seed:\n  - type: \"drand\"\n    time: \"2026-12-14T00:00:00Z\"\n    window_minutes: 15\n", "has no window")]
    [InlineData("seed:\n  - type: \"ethereum\"\n    time: \"2026-12-14T00:00:00Z\"\n    height: 5\n", "not a height")]
    [InlineData("seed:\n  - type: \"ethereum\"\n    time: \"2026-12-14T00:00:00Z\"\n  - type: \"ethereum\"\n    time: \"2026-12-14T11:00:00+11:00\"\n", "listed twice")]
    [InlineData("seed:\n  - type: nist\n    time: \"2026-12-14T00:00:00Z\"\n", "double quotes")]
    [InlineData("seed:\n  - type: \"nist\"\n    time: \"2026-12-14T00:00:00\"\n", "with a time zone")]
    [InlineData("seed:\n  - type: \"nist\"\n    time: \"14/12/2026 11am\"\n", "with a time zone")]
    [InlineData("seed:\n  - type: \"nist\"\n", "needs a time")]
    [InlineData("seed:\n  - type: \"bitcoin\"\n", "needs a height")]
    [InlineData("seed:\n  - type: \"bitcoin\"\n    time: \"2026-12-14T00:00:00Z\"\n", "not a time")]
    [InlineData("seed:\n  - type: \"bitcoin\"\n    height: 980062\n    window_minutes: 15\n", "has no window")]
    [InlineData("seed:\n  - type: \"bitcoin\"\n    height: \"980062\"\n", "Bitcoin block number")]
    [InlineData("seed:\n  - type: \"bitcoin\"\n    height: -5\n", "Bitcoin block number")]
    [InlineData("seed:\n  - type: \"nist\"\n    time: \"2026-12-14T00:00:00Z\"\n    height: 5\n", "not a height")]
    [InlineData("seed:\n  - type: \"bitcoin\"\n    height: 980062\n  - type: \"bitcoin\"\n    height: 980062\n", "listed twice")]
    [InlineData("seed:\n  - time: \"2026-12-14T00:00:00Z\"\n", "has no type")]
    [InlineData("seed:\n  - type: \"nist\"\n    time: \"2026-12-14T00:00:00Z\"\n    window_minutes: 0\n", "from 1 to 1440")]
    [InlineData("seed:\n  - type: \"nist\"\n    time: \"2026-12-14T00:00:00Z\"\n    window_minutes: \"15\"\n", "from 1 to 1440")]
    [InlineData("seed:\n  - type: \"nist\"\n    time: \"2026-12-14T00:00:00Z\"\n    window_minutes: 015\n", "from 1 to 1440")]
    [InlineData("seed:\n  - type: \"nist\"\n    time: \"2026-12-14T00:00:00Z\"\n    round: 5\n", "Unknown key \"round\"")]
    [InlineData("seed:\n  - type: \"nist\"\n    time: \"2026-12-14T00:00:00Z\"\n  - type: \"nist\"\n    time: \"2026-12-14T11:00:00+11:00\"\n", "listed twice")]
    [InlineData("seed: \"nist\"\n", "at least one source")]
    public void A_bad_seed_section_is_an_error(string seedSection, string message)
    {
        var check = CheckSeed(seedSection);
        Assert.False(check.Ok);
        Assert.Contains(check.Errors, e => e.Message.Contains(message));
    }
}
