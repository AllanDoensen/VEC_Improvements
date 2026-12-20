using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using VerifiableDraw.Sources;

namespace VerifiableDraw.Tests;

// Tests for the NIST Randomness Beacon module. They use two real,
// consecutive pulses and NIST's certificate, saved in TestData/nist, and a
// fake server, so they don't need the internet.
public class NistBeaconTests
{
    static string Nist(string file) => File.ReadAllText(Path.Combine(TestFiles.TestData, "nist", file));

    static readonly string Pulse41 = Nist("pulse-2062983.json"); // 2026-12-14T09:41:00Z
    static readonly string Pulse42 = Nist("pulse-2062984.json"); // 2026-12-14T09:42:00Z
    static readonly string CertificatePem = Nist("certificate.pem");

    static readonly DateTimeOffset At41 = DateTimeOffset.Parse("2026-12-14T09:41:00Z");
    static readonly DateTimeOffset At41_30 = DateTimeOffset.Parse("2026-12-14T09:41:30Z");
    static readonly DateTimeOffset At42 = DateTimeOffset.Parse("2026-12-14T09:42:00Z");

    const string Value42 = "4811afffa9f593cfd8bdc510772830824db5dd7d2d2d91b26854d1e7798dd33802ea71c3325b8a08b22026534d4dd8a3ac3087c619788ce68cb6654153cead84";
    const string Base = "https://beacon.test/beacon/2.0";

    static X509Certificate2 Certificate() =>
        X509CertificateLoader.LoadCertificate(X509Certificate2.CreateFromPem(CertificatePem).RawData);

    // A fake beacon: answers each URL from a table, and 404 for anything else.
    class FakeServer(Dictionary<string, string> pages) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(pages.TryGetValue(request.RequestUri!.ToString(), out var body)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) }
                : new HttpResponseMessage(HttpStatusCode.NotFound));
    }

    static string Ms(DateTimeOffset t) => t.ToUnixTimeMilliseconds().ToString();

    // The pages a real beacon would give for a request at the given time.
    static Dictionary<string, string> Pages(DateTimeOffset requested, string pulse = null!, string previous = null!, string pem = null!) => new()
    {
        [$"{Base}/pulse/time/{Ms(requested)}"] = pulse ?? Pulse42,
        [$"{Base}/pulse/time/previous/{Ms(At42)}"] = previous ?? Pulse41,
        [$"{Base}/certificate/{NistPulse.Parse(pulse ?? Pulse42).CertificateId}"] = pem ?? CertificatePem,
    };

    static NistBeacon Beacon(Dictionary<string, string> pages, string trustProblem = null!) =>
        new(new HttpClient(new FakeServer(pages)), Base,
            (_, _) => trustProblem == null ? new CertificateTrust(null, TestFiles.NistIssuers()) : CertificateTrust.Refused(trustProblem));

    static async Task<string> Fails(NistBeacon beacon, DateTimeOffset time) =>
        (await Assert.ThrowsAsync<SeedSourceException>(() => beacon.GetPulseAtOrAfterAsync(time))).Message;

    // ------------------------------------------------------ one pulse

    [Fact]
    public void A_real_pulse_reads_correctly()
    {
        var p = NistPulse.Parse(Pulse42);
        Assert.Equal("https://beacon.nist.gov/beacon/2.0/chain/2/pulse/2062984", p.Uri);
        Assert.Equal(2UL, p.ChainIndex);
        Assert.Equal(2062984UL, p.PulseIndex);
        Assert.Equal(At42, p.TimeStamp);
        Assert.Equal(60000U, p.Period);
        Assert.Equal(NistPulse.Parse(Pulse41).OutputValue, p.PreviousOutputValue);
    }

    [Fact]
    public void A_real_pulse_passes_every_check()
    {
        var cert = Certificate();
        foreach (var json in new[] { Pulse41, Pulse42 })
        {
            var p = NistPulse.Parse(json);
            Assert.True(p.OutputValueIsCorrect());
            Assert.True(p.CertificateIdMatches(cert));
            Assert.True(p.SignatureIsValid(cert));
        }
    }

    [Fact]
    public void Changing_any_part_of_a_pulse_is_detected()
    {
        var real = NistPulse.Parse(Pulse42);
        // Change one hex digit of the random value.
        string digit = real.LocalRandomValue[..1] == "0" ? "1" : "0";
        var changed = NistPulse.Parse(Pulse42.Replace(real.LocalRandomValue, digit + real.LocalRandomValue[1..]));
        Assert.False(changed.OutputValueIsCorrect());
        Assert.False(changed.SignatureIsValid(Certificate()));
    }

    [Fact]
    public void Something_that_is_not_a_pulse_is_rejected()
    {
        Assert.Throws<SeedSourceException>(() => NistPulse.Parse("{\"error\": \"no\"}"));
        Assert.Throws<SeedSourceException>(() => NistPulse.Parse("<html>"));
    }

    // ------------------------------------------------ the time rule

    [Fact]
    public async Task Gives_the_first_pulse_after_a_time_between_pulses()
    {
        var result = await Beacon(Pages(At41_30)).GetPulseAtOrAfterAsync(At41_30);
        Assert.Equal(2062984UL, result.Pulse.PulseIndex);
        Assert.Equal(Value42, result.Value);
        Assert.Empty(result.Notes);
    }

    [Fact]
    public async Task Gives_the_pulse_exactly_at_the_time()
    {
        var result = await Beacon(Pages(At42)).GetPulseAtOrAfterAsync(At42);
        Assert.Equal(2062984UL, result.Pulse.PulseIndex);
    }

    [Fact]
    public async Task Works_with_any_time_zone()
    {
        var melbourne = new DateTimeOffset(2026, 12, 14, 20, 41, 30, TimeSpan.FromHours(11)); // = At41_30
        var result = await Beacon(Pages(At41_30)).GetPulseAtOrAfterAsync(melbourne);
        Assert.Equal(Value42, result.Value);
    }

    [Fact]
    public async Task A_pulse_before_the_time_is_refused()
    {
        var pages = Pages(At41_30, pulse: Pulse41);
        Assert.Contains("before", await Fails(Beacon(pages), At41_30));
    }

    [Fact]
    public async Task A_pulse_that_is_not_the_first_after_the_time_is_refused()
    {
        // A wrong answer: for 09:40:30, the 09:42 pulse, though 09:41 came first.
        var at40_30 = DateTimeOffset.Parse("2026-12-14T09:40:30Z");
        Assert.Contains("isn't the first", await Fails(Beacon(Pages(at40_30)), at40_30));
    }

    [Fact]
    public async Task A_time_with_no_pulse_yet_is_reported()
    {
        var future = DateTimeOffset.Parse("2030-01-01T00:00:00Z");
        Assert.Contains("hasn't published a pulse", await Fails(Beacon(new()), future));
    }

    // ------------------------------------------------------ the checks

    [Fact]
    public async Task A_broken_chain_is_refused()
    {
        var previousValue = NistPulse.Parse(Pulse41).OutputValue;
        var broken = Pulse42.Replace(previousValue, new string('A', previousValue.Length));
        Assert.Contains("chain is broken", await Fails(Beacon(Pages(At41_30, pulse: broken)), At41_30));
    }

    [Fact]
    public async Task An_untrusted_certificate_is_refused()
    {
        Assert.Contains("isn't trusted: not ours", await Fails(Beacon(Pages(At41_30), "not ours"), At41_30));
    }

    [Fact]
    public async Task A_different_certificate_is_refused()
    {
        using var key = RSA.Create(2048);
        var other = new CertificateRequest("CN=engine.beacon.nist.gov", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        var pages = Pages(At41_30, pem: other.ExportCertificatePem());
        Assert.Contains("isn't the one the pulse names", await Fails(Beacon(pages), At41_30));
    }

    [Fact]
    public void A_certificate_that_is_not_NISTs_is_not_trusted()
    {
        using var key = RSA.Create(2048);
        var other = new CertificateRequest("CN=example.com, O=Example", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        Assert.Contains("not to NIST's beacon", NistBeacon.TrustOnThisComputer(other, DateTimeOffset.UtcNow).Problem);
        Assert.Contains("not to NIST's beacon", NistBeacon.TrustInEvidence(other, TestFiles.NistIssuers(), At42).Problem);
    }

    [Fact]
    public void A_self_signed_certificate_named_like_NISTs_is_not_trusted()
    {
        using var key = RSA.Create(2048);
        var fake = new CertificateRequest("CN=engine.beacon.nist.gov, O=National Institute of Standards and Technology", key,
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        Assert.Contains("doesn't chain to a trusted", NistBeacon.TrustOnThisComputer(fake, DateTimeOffset.UtcNow).Problem);
        // Nor does it help to give it as its own issuer in the evidence.
        Assert.NotNull(NistBeacon.TrustInEvidence(fake, new() { fake }, DateTimeOffset.UtcNow).Problem);
    }

    // ------------------------------------- the chain in the evidence

    [Fact]
    public void The_saved_chain_is_NISTs_whole_chain_at_the_pulse_time()
    {
        var trust = NistBeacon.TrustInEvidence(Certificate(), TestFiles.NistIssuers(), At42);
        Assert.Null(trust.Problem);
        Assert.Equal(2, trust.Issuers.Count);
        Assert.Contains("CN=DigiCert Global Root G2", trust.Issuers[1].Subject);
    }

    [Fact]
    public void A_chain_without_its_root_is_refused()
    {
        var issuers = TestFiles.NistIssuers();
        Assert.Contains("isn't a root", NistBeacon.TrustInEvidence(Certificate(), issuers.Take(1).ToList(), At42).Problem);
        Assert.Contains("doesn't give the certificates", NistBeacon.TrustInEvidence(Certificate(), new(), At42).Problem);
        Assert.Contains("doesn't give the certificates", NistBeacon.TrustInEvidence(Certificate(), null!, At42).Problem);
    }

    [Fact]
    public void A_chain_in_the_wrong_order_or_with_extra_certificates_is_refused()
    {
        var issuers = TestFiles.NistIssuers();
        Assert.NotNull(NistBeacon.TrustInEvidence(Certificate(), new() { issuers[1], issuers[0] }, At42).Problem);
        Assert.NotNull(NistBeacon.TrustInEvidence(Certificate(), new() { issuers[0], issuers[0], issuers[1] }, At42).Problem);
    }

    [Fact]
    public void A_chain_to_another_root_is_refused()
    {
        using var key = RSA.Create(2048);
        var otherRoot = new CertificateRequest("CN=DigiCert Global Root G2, O=DigiCert Inc", key, HashAlgorithmName.SHA256,
                RSASignaturePadding.Pkcs1)
            .CreateSelfSigned(DateTimeOffset.Parse("2020-01-01Z"), DateTimeOffset.Parse("2040-01-01Z"));
        var issuers = TestFiles.NistIssuers();
        Assert.Contains("don't make a valid chain",
            NistBeacon.TrustInEvidence(Certificate(), new() { issuers[0], otherRoot }, At42).Problem);
    }

    [Fact]
    public void A_chain_is_checked_as_at_the_pulse_time()
    {
        // NIST's test certificate was issued on 21 October 2026.
        Assert.Contains("don't make a valid chain",
            NistBeacon.TrustInEvidence(Certificate(), TestFiles.NistIssuers(), DateTimeOffset.Parse("2026-01-01Z")).Problem);
    }

    // -------------------------------------------------- command line

    [Theory]
    [InlineData("2026-11-09T14:00:00+11:00", "2026-11-09T03:00:00Z")]
    [InlineData("2026-11-09T03:00:00Z", "2026-11-09T03:00:00Z")]
    [InlineData("2026-11-09T03:00Z", "2026-11-09T03:00:00Z")]
    public void Times_with_a_zone_are_accepted(string text, string utc)
    {
        Assert.True(Cli.TryParseTime(text, out var time));
        Assert.Equal(DateTimeOffset.Parse(utc), time);
    }

    [Theory]
    [InlineData("2026-11-09T14:00:00")]   // no time zone
    [InlineData("2026-11-09")]
    [InlineData("9 November 2026 2pm")]
    [InlineData("2026-13-09T14:00:00Z")]  // no month 13
    public void Times_without_a_zone_or_badly_written_are_refused(string text)
    {
        Assert.False(Cli.TryParseTime(text, out _));
    }

    [Fact]
    public void The_seed_command_refuses_a_time_without_a_zone()
    {
        var errors = new StringWriter();
        Assert.Equal(1, Cli.Run(new[] { "seed", "nist", "2026-11-09T14:00:00" }, new StringWriter(), errors));
        Assert.Contains("time zone", errors.ToString());
    }

    // --------------------------------------------- the real beacon

    // Talks to NIST's real beacon, so it only runs when asked. From BallotDraw/:
    //   dotnet test --project Code/VerifiableDraw/Tests -- --explicit only
    [Fact(Explicit = true)]
    public async Task The_real_beacon_gives_the_saved_pulse()
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("VerifiableDraw-tests");
        var result = await new NistBeacon(http).GetPulseAtOrAfterAsync(At41_30);
        Assert.Equal(Value42, result.Value);
    }
}
