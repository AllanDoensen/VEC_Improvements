using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace VerifiableDraw.Sources
{
    // A problem getting or checking a seed source's value.
    public class SeedSourceException : Exception
    {
        public SeedSourceException(string message) : base(message) { }
    }

    // One pulse from the NIST Randomness Beacon (version 2.0), as NIST
    // publishes it. See NISTIR 8213, "A Reference for Randomness Beacons".
    public class NistPulse
    {
        public string Json { get; private set; }
        public string Uri { get; private set; }
        public string Version { get; private set; }
        public uint CipherSuite { get; private set; }
        public uint Period { get; private set; }
        public string CertificateId { get; private set; }
        public ulong ChainIndex { get; private set; }
        public ulong PulseIndex { get; private set; }
        public string TimeStampText { get; private set; }
        public DateTimeOffset TimeStamp { get; private set; }
        public string LocalRandomValue { get; private set; }
        public string ExternalSourceId { get; private set; }
        public uint ExternalStatusCode { get; private set; }
        public string ExternalValue { get; private set; }
        public List<(string Type, string Uri, string Value)> ListValues { get; private set; }
        public string PrecommitmentValue { get; private set; }
        public uint StatusCode { get; private set; }
        public string SignatureValue { get; private set; }
        public string OutputValue { get; private set; }

        // The output value of the pulse before this one, as this pulse records it.
        public string PreviousOutputValue =>
            ListValues.FirstOrDefault(v => v.Type == "previous").Value;

        // Reads a pulse from NIST's JSON: { "pulse": { ... } }.
        public static NistPulse Parse(string json)
        {
            try
            {
                using var document = JsonDocument.Parse(json);
                var p = document.RootElement.GetProperty("pulse");
                var external = p.GetProperty("external");
                var pulse = new NistPulse
                {
                    Json = json,
                    Uri = p.GetProperty("uri").GetString(),
                    Version = p.GetProperty("version").GetString(),
                    CipherSuite = p.GetProperty("cipherSuite").GetUInt32(),
                    Period = p.GetProperty("period").GetUInt32(),
                    CertificateId = p.GetProperty("certificateId").GetString(),
                    ChainIndex = p.GetProperty("chainIndex").GetUInt64(),
                    PulseIndex = p.GetProperty("pulseIndex").GetUInt64(),
                    TimeStampText = p.GetProperty("timeStamp").GetString(),
                    LocalRandomValue = p.GetProperty("localRandomValue").GetString(),
                    ExternalSourceId = external.GetProperty("sourceId").GetString(),
                    ExternalStatusCode = external.GetProperty("statusCode").GetUInt32(),
                    ExternalValue = external.GetProperty("value").GetString(),
                    ListValues = p.GetProperty("listValues").EnumerateArray()
                        .Select(v => (v.GetProperty("type").GetString(), v.GetProperty("uri").GetString(), v.GetProperty("value").GetString()))
                        .ToList(),
                    PrecommitmentValue = p.GetProperty("precommitmentValue").GetString(),
                    StatusCode = p.GetProperty("statusCode").GetUInt32(),
                    SignatureValue = p.GetProperty("signatureValue").GetString(),
                    OutputValue = p.GetProperty("outputValue").GetString(),
                };
                pulse.TimeStamp = DateTimeOffset.Parse(pulse.TimeStampText, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AssumeUniversal);
                if (pulse.Version != "2.0" || pulse.CipherSuite != 0)
                    throw new SeedSourceException($"The pulse is version {pulse.Version}, cipher suite {pulse.CipherSuite}. Only version 2.0, cipher suite 0 is supported.");
                return pulse;
            }
            catch (Exception e) when (e is JsonException || e is KeyNotFoundException || e is InvalidOperationException
                                      || e is FormatException)
            {
                throw new SeedSourceException($"NIST's reply isn't a pulse in the expected format: {e.Message}");
            }
        }

        // The pulse's fields in NIST's byte format, up to but not including
        // the signature: this is what NIST signs. Text is UTF-8, hex values
        // are raw bytes, and each text or byte value is preceded by its length
        // as 4 bytes. Numbers are 4 or 8 bytes. All most significant byte first.
        public byte[] SignedBytes()
        {
            var b = new MemoryStream();
            void U32(uint v) { Span<byte> x = stackalloc byte[4]; BinaryPrimitives.WriteUInt32BigEndian(x, v); b.Write(x); }
            void U64(ulong v) { Span<byte> x = stackalloc byte[8]; BinaryPrimitives.WriteUInt64BigEndian(x, v); b.Write(x); }
            void Bytes(byte[] v) { U32((uint)v.Length); b.Write(v); }
            void Text(string v) => Bytes(Encoding.UTF8.GetBytes(v));
            void Hex(string v) => Bytes(Convert.FromHexString(v));

            Text(Uri);
            Text(Version);
            U32(CipherSuite);
            U32(Period);
            Hex(CertificateId);
            U64(ChainIndex);
            U64(PulseIndex);
            Text(TimeStampText);
            Hex(LocalRandomValue);
            Hex(ExternalSourceId);
            U32(ExternalStatusCode);
            Hex(ExternalValue);
            foreach (var v in ListValues)
                Hex(v.Value);
            Hex(PrecommitmentValue);
            U32(StatusCode);
            return b.ToArray();
        }

        // The output value must be SHA-512 of the signed bytes followed by
        // the signature itself. This ties the value to everything in the pulse.
        public bool OutputValueIsCorrect()
        {
            byte[] input = SignedBytes().Concat(Convert.FromHexString(SignatureValue)).ToArray();
            return Convert.ToHexString(SHA512.HashData(input)).Equals(OutputValue, StringComparison.OrdinalIgnoreCase);
        }

        // The certificate the pulse names must be the one given: its ID is
        // the SHA-512 of the certificate.
        public bool CertificateIdMatches(X509Certificate2 certificate) =>
            Convert.ToHexString(SHA512.HashData(certificate.RawData)).Equals(CertificateId, StringComparison.OrdinalIgnoreCase);

        // NIST signs the pulse with RSA (PKCS #1 v1.5) and SHA-512.
        public bool SignatureIsValid(X509Certificate2 certificate)
        {
            using var rsa = certificate.GetRSAPublicKey();
            return rsa != null && rsa.VerifyData(SignedBytes(), Convert.FromHexString(SignatureValue),
                HashAlgorithmName.SHA512, RSASignaturePadding.Pkcs1);
        }
    }

    // NIST might still publish a pulse in the window, or couldn't be asked:
    // the draw must wait and try again.
    public class NistNotYetException : SeedSourceException
    {
        public NistNotYetException(string message) : base(message) { }
    }

    // What a draw gets from NIST for one window. Pulse is the pulse used, or
    // null if NIST is left out (LeftOutReason says why). Previous is the pulse
    // before the first in the window, AfterWindow the first pulse after the
    // window when no valid one was found in it: together with Skipped, they
    // show what NIST published.
    public record NistWindowResult(DateTimeOffset Time, TimeSpan Window, NistPulse Pulse, NistPulse Previous,
                                   List<(NistPulse Pulse, string Reason)> Skipped, NistPulse AfterWindow,
                                   Dictionary<string, X509Certificate2> Certificates, string LeftOutReason,
                                   Dictionary<string, List<X509Certificate2>> Issuers = null)
    {
        public string Value => Pulse?.OutputValue.ToLowerInvariant();
    }

    // Whether NIST's certificate is trusted at a time: null Problem if it is,
    // with the certificates that issued it, from the one that signed it up to
    // and including the root certificate authority.
    public record CertificateTrust(string Problem, List<X509Certificate2> Issuers)
    {
        public static CertificateTrust Refused(string problem) => new(problem, null);
    }

    // A pulse that passed every check, with what was used to check it.
    public record NistBeaconResult(DateTimeOffset RequestedTime, NistPulse Pulse, NistPulse Previous,
                                   X509Certificate2 Certificate, List<string> Notes)
    {
        // The value to use as (part of) a draw seed: the pulse's output
        // value, 512 bits, as lowercase hex.
        public string Value => Pulse.OutputValue.ToLowerInvariant();
    }

    // Gets the NIST Randomness Beacon pulse for a given time, and checks it.
    //
    // The rule: use the first pulse whose time stamp is at or after the
    // given time. So the value can't be known before that time. To be sure
    // it is the first, the pulse before it must have a time stamp before
    // the given time. (Pulses are usually a minute apart, but there are gaps.)
    //
    // Checks, all of which must pass:
    //   - the pulse is the first at or after the time (as above)
    //   - its output value is correct for its contents and signature
    //   - it links to the pulse before it (the chain is unbroken)
    //   - its certificate is the one it names, is NIST's, and was issued by
    //     a certificate authority this computer trusts (when drawing), or by
    //     the issuers recorded in the evidence (when verifying)
    //   - NIST's signature on it is valid
    public class NistBeacon
    {
        public const string DefaultBaseUrl = "https://beacon.nist.gov/beacon/2.0";

        readonly HttpClient http;
        readonly string baseUrl;
        readonly Func<X509Certificate2, DateTimeOffset, CertificateTrust> trustCheck;

        // trustCheck says whether the certificate is trusted at the given
        // time, and gives its issuers. Normally leave it out: the draw then
        // uses this computer's trusted certificate authorities. verify uses
        // the issuers in the evidence; tests use their own.
        public NistBeacon(HttpClient http, string baseUrl = DefaultBaseUrl,
                          Func<X509Certificate2, DateTimeOffset, CertificateTrust> trustCheck = null)
        {
            this.http = http;
            this.baseUrl = baseUrl.TrimEnd('/');
            this.trustCheck = trustCheck ?? TrustOnThisComputer;
        }

        public async Task<NistBeaconResult> GetPulseAtOrAfterAsync(DateTimeOffset time)
        {
            var (pulse, previous) = await FirstAtOrAfterAsync(time)
                ?? throw new SeedSourceException($"NIST hasn't published a pulse at or after {Utc(time)} yet.");
            var certificates = new Dictionary<string, X509Certificate2>(StringComparer.OrdinalIgnoreCase);
            var issuers = new Dictionary<string, List<X509Certificate2>>(StringComparer.OrdinalIgnoreCase);
            string problem = await ProblemAsync(pulse, certificates, issuers);
            if (problem != null)
                throw new SeedSourceException(problem);
            return new NistBeaconResult(time, pulse, previous, certificates[pulse.CertificateId], Notes(pulse));
        }

        // For a draw: the first valid pulse whose time stamp is from the given
        // time to the end of the window. Invalid pulses in the window are
        // skipped, with the reason. If there is no valid pulse in the window,
        // NIST is left out of the seed.
        //
        // Whether NIST is left out must be the same whenever anyone checks,
        // so it depends only on the pulses NIST has published, never on
        // whether NIST could be reached. If NIST can't be reached, or might
        // still publish a pulse in the window, this stops with an error
        // instead (NistNotYetException), and the draw must wait.
        public async Task<NistWindowResult> GetForWindowAsync(DateTimeOffset time, TimeSpan window, DateTimeOffset now)
        {
            var end = time + window;
            var certificates = new Dictionary<string, X509Certificate2>(StringComparer.OrdinalIgnoreCase);
            var issuers = new Dictionary<string, List<X509Certificate2>>(StringComparer.OrdinalIgnoreCase);
            var skipped = new List<(NistPulse Pulse, string Reason)>();
            // Pulses are published at their time stamps. Allow a minute for that.
            bool windowOver = now > end + TimeSpan.FromMinutes(1);

            var first = await FirstAtOrAfterAsync(time);
            if (first == null)
            {
                if (!windowOver)
                    throw new NistNotYetException($"NIST hasn't published a pulse at or after {Utc(time)} yet. "
                        + $"Try again after {Utc(end + TimeSpan.FromMinutes(1))}, when the window ends.");
                return new NistWindowResult(time, window, null, null, skipped, null, certificates,
                    $"NIST published no pulse from {Utc(time)} to {Utc(end)}.", issuers);
            }
            var (pulse, previous) = first.Value;
            while (true)
            {
                if (pulse.TimeStamp > end)
                    return new NistWindowResult(time, window, null, previous, skipped, pulse, certificates,
                        skipped.Count == 0
                            ? $"NIST published no pulse from {Utc(time)} to {Utc(end)}: the first after {Utc(time)} is at {Utc(pulse.TimeStamp)}."
                            : $"NIST published no valid pulse from {Utc(time)} to {Utc(end)}: "
                              + $"{skipped.Count} pulse{(skipped.Count == 1 ? " was" : "s were")} invalid, and the next is at {Utc(pulse.TimeStamp)}.",
                        issuers);

                string problem = await ProblemAsync(pulse, certificates, issuers);
                if (problem == null)
                    return new NistWindowResult(time, window, pulse, previous, skipped, null, certificates, null, issuers);
                skipped.Add((pulse, problem));

                string json = await GetAsync($"{baseUrl}/pulse/time/next/{pulse.TimeStamp.ToUnixTimeMilliseconds()}");
                if (json == null)
                {
                    if (!windowOver)
                        throw new NistNotYetException($"NIST's pulse at {Utc(pulse.TimeStamp)} isn't valid ({problem}), and NIST "
                            + $"hasn't published the next one yet. Try again after {Utc(end + TimeSpan.FromMinutes(1))}, when the window ends.");
                    return new NistWindowResult(time, window, null, previous, skipped, null, certificates,
                        $"NIST published no valid pulse from {Utc(time)} to {Utc(end)}: "
                        + $"{skipped.Count} pulse{(skipped.Count == 1 ? " was" : "s were")} invalid, and nothing after.", issuers);
                }
                var next = NistPulse.Parse(json);
                CheckLink(pulse, next);
                pulse = next;
            }
        }

        // The first pulse at or after the time, and the one before it, with
        // the checks that it really is the first. Null if there isn't one yet.
        async Task<(NistPulse Pulse, NistPulse Previous)?> FirstAtOrAfterAsync(DateTimeOffset time)
        {
            // NIST returns the pulse at the given time, or the next one after it.
            string json = await GetAsync($"{baseUrl}/pulse/time/{time.ToUnixTimeMilliseconds()}");
            if (json == null)
                return null;
            var pulse = NistPulse.Parse(json);
            if (pulse.TimeStamp < time)
                throw new SeedSourceException($"NIST returned the pulse at {Utc(pulse.TimeStamp)}, which is before {Utc(time)}.");

            var previous = NistPulse.Parse(await GetAsync(
                $"{baseUrl}/pulse/time/previous/{pulse.TimeStamp.ToUnixTimeMilliseconds()}")
                ?? throw new SeedSourceException($"NIST has no pulse before {Utc(pulse.TimeStamp)}."));
            if (previous.TimeStamp >= time)
                throw new SeedSourceException($"The pulse at {Utc(pulse.TimeStamp)} isn't the first at or after {Utc(time)}: "
                    + $"there's one at {Utc(previous.TimeStamp)}.");
            CheckLink(previous, pulse);
            if (!previous.OutputValueIsCorrect())
                throw new SeedSourceException($"{previous.Uri} has an output value that doesn't match its contents.");
            return (pulse, previous);
        }

        // A pulse must be the next in the same chain, and record the output
        // value of the one before it.
        static void CheckLink(NistPulse before, NistPulse after)
        {
            if (before.ChainIndex != after.ChainIndex || before.PulseIndex + 1 != after.PulseIndex)
                throw new SeedSourceException($"The pulse before {after.Uri} isn't the one just before it in the same chain.");
            if (!string.Equals(after.PreviousOutputValue, before.OutputValue, StringComparison.OrdinalIgnoreCase))
                throw new SeedSourceException($"{after.Uri} doesn't link to the pulse before it: the chain is broken.");
        }

        // What's wrong with the pulse itself, or null if it's valid. Problems
        // with NIST's server or certificate stop everything instead.
        async Task<string> ProblemAsync(NistPulse pulse, Dictionary<string, X509Certificate2> certificates,
                                        Dictionary<string, List<X509Certificate2>> issuers)
        {
            if (!pulse.OutputValueIsCorrect())
                return $"{pulse.Uri} has an output value that doesn't match its contents.";
            if (!certificates.TryGetValue(pulse.CertificateId, out var certificate))
            {
                string pem = await GetAsync($"{baseUrl}/certificate/{pulse.CertificateId}")
                    ?? throw new SeedSourceException($"NIST has no certificate with the ID {pulse.CertificateId}.");
                try
                {
                    certificate = X509CertificateLoader.LoadCertificate(X509Certificate2.CreateFromPem(pem).RawData);
                }
                catch (CryptographicException e)
                {
                    throw new SeedSourceException($"NIST's certificate couldn't be read: {e.Message}");
                }
                if (!pulse.CertificateIdMatches(certificate))
                    throw new SeedSourceException("The certificate NIST returned isn't the one the pulse names.");
                certificates[pulse.CertificateId] = certificate;
            }
            var trust = trustCheck(certificate, pulse.TimeStamp);
            if (trust.Problem != null)
                throw new SeedSourceException($"NIST's certificate isn't trusted: {trust.Problem}");
            issuers[pulse.CertificateId] = trust.Issuers;
            if (!pulse.SignatureIsValid(certificate))
                return $"NIST's signature on {pulse.Uri} isn't valid. "
                    + "(NIST has said that pulses 1925734 to 1996050 on chain 2 name the wrong certificate, so those can't be checked.)";
            return null;
        }

        static List<string> Notes(NistPulse pulse) => pulse.StatusCode == 0 ? new List<string>() : new List<string>
        {
            $"The pulse has status code {pulse.StatusCode}, which NIST uses to flag events such as a gap "
                + "before the pulse or a new certificate. The checks passed regardless."
        };

        // The page at the URL, or null if NIST says there's nothing there (404).
        async Task<string> GetAsync(string url)
        {
            HttpResponseMessage response;
            try
            {
                response = await http.GetAsync(url);
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException)
            {
                throw new SeedSourceException($"Can't reach NIST's beacon ({url}): {e.Message}");
            }
            using (response)
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                    return null;
                if (!response.IsSuccessStatusCode)
                    throw new SeedSourceException($"NIST's beacon answered {(int)response.StatusCode} {response.ReasonPhrase} for {url}.");
                return await response.Content.ReadAsStringAsync();
            }
        }

        // For a draw: the certificate must be NIST's beacon certificate, and
        // must chain to a certificate authority this computer trusts, as at
        // the pulse's time. Gives the certificates that issued it, up to and
        // including the root, which the draw records in its evidence.
        public static CertificateTrust TrustOnThisComputer(X509Certificate2 certificate, DateTimeOffset at)
        {
            string notNist = NotNistProblem(certificate);
            if (notNist != null)
                return CertificateTrust.Refused(notNist);
            using var chain = new X509Chain();
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.VerificationTime = at.UtcDateTime;
            if (!chain.Build(certificate))
                return CertificateTrust.Refused("it doesn't chain to a trusted certificate authority ("
                    + string.Join(", ", chain.ChainStatus.Select(s => s.Status)) + ").");
            return new CertificateTrust(null, chain.ChainElements.Skip(1)
                .Select(e => X509CertificateLoader.LoadCertificate(e.Certificate.RawData)).ToList());
        }

        // For verify: the certificate must be NIST's beacon certificate, and
        // the issuers recorded in the evidence must be its whole chain, as at
        // the pulse's time: each signed by the next, ending in a root that
        // signed itself. Nothing on this computer is used, so the answer is
        // the same on every computer, and stays the same after a root
        // certificate authority is retired. Whether that root was trusted
        // when the draw was run is checked by the draw, not here.
        public static CertificateTrust TrustInEvidence(X509Certificate2 certificate, List<X509Certificate2> issuers,
                                                       DateTimeOffset at)
        {
            string notNist = NotNistProblem(certificate);
            if (notNist != null)
                return CertificateTrust.Refused(notNist);
            if (issuers == null || issuers.Count == 0)
                return CertificateTrust.Refused("the evidence doesn't give the certificates that issued it.");
            var root = issuers[^1];
            if (!root.SubjectName.RawData.AsSpan().SequenceEqual(root.IssuerName.RawData))
                return CertificateTrust.Refused($"the last certificate in its chain, \"{root.Subject}\", isn't a root: "
                    + "it didn't sign itself.");
            using var chain = new X509Chain();
            chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
            chain.ChainPolicy.VerificationTime = at.UtcDateTime;
            chain.ChainPolicy.DisableCertificateDownloads = true;
            chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.CustomTrustStore.Add(root);
            chain.ChainPolicy.ExtraStore.AddRange(issuers.Take(issuers.Count - 1).ToArray());
            if (!chain.Build(certificate))
                return CertificateTrust.Refused("the certificates in the evidence don't make a valid chain from it to the root ("
                    + string.Join(", ", chain.ChainStatus.Select(s => s.Status)) + ").");
            var built = chain.ChainElements.Skip(1).Select(e => e.Certificate.Thumbprint).ToList();
            if (!built.SequenceEqual(issuers.Select(c => c.Thumbprint)))
                return CertificateTrust.Refused("the certificates in the evidence aren't exactly its chain, in order.");
            return new CertificateTrust(null, issuers);
        }

        static string NotNistProblem(X509Certificate2 certificate)
        {
            var subject = certificate.SubjectName.Name ?? "";
            if (!subject.Contains("O=National Institute of Standards and Technology", StringComparison.Ordinal)
                || certificate.GetNameInfo(X509NameType.SimpleName, false) != "engine.beacon.nist.gov")
                return $"it belongs to \"{subject}\", not to NIST's beacon (engine.beacon.nist.gov).";
            return null;
        }

        static string Utc(DateTimeOffset t) => t.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
    }
}
