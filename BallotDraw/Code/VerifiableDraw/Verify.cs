using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using VerifiableDraw.Sources;
using VerifyException = VerifiableDraw.FileProblemException;

namespace VerifiableDraw
{
    // What verify found. Failure is null if the draw result is verified.
    public class VerifyReport
    {
        public List<string> Checked { get; } = new();
        public List<string> NotChecked { get; } = new();
        public string ResultVersion { get; set; }
        public string Failure { get; set; }
        public bool Verified => Failure == null;
    }

    // Checks a draw result against its published draw file, without any
    // seed source's website.
    //
    // It reads the published draw file (which must be exactly what the
    // program writes), and checks that the draw result names its
    // fingerprint. It rebuilds each source's result from the evidence in the
    // draw result and checks it with the same code the draw uses: NIST's
    // pulses (replayed through the draw's own NIST code, from the evidence
    // alone), Bitcoin's headers, drand's signature and Ethereum's headers. It
    // combines the values into the seed, draws every draw again, and writes
    // the draw result again, with the version it names. The result must be
    // the draw result given, byte for byte. So every value, every piece of
    // evidence and every order in it is exactly what the program makes from
    // that evidence and that published draw file.
    //
    // NIST's certificate is checked against the chain of issuers in the
    // evidence, not this computer's trusted certificate authorities, so the
    // answer is the same on every computer, at any time.
    //
    // What the evidence can't show is listed in NotChecked: for example,
    // that an Ethereum block was finalized. Anyone can look those up.
    public static class Verify
    {
        public static VerifyReport Run(byte[] published, byte[] result)
        {
            var report = new VerifyReport();
            try
            {
                Check(published, result, report);
            }
            catch (Exception e) when (e is FileProblemException || e is SeedSourceException)
            {
                report.Failure = e.Message;
            }
            return report;
        }

        static void Check(byte[] publishedBytes, byte[] resultBytes, VerifyReport report)
        {
            PublishedDraw published;
            try
            {
                published = PublishedDrawFile.Read(publishedBytes);
            }
            catch (FileProblemException e)
            {
                throw new VerifyException($"The published draw file doesn't hold up: {e.Message}");
            }
            var plan = published.Plan;

            string text = Yaml.Text(resultBytes, "draw result");
            var root = Yaml.Root(text, "draw result");
            string method = Text(root, "method");
            report.ResultVersion = Text(root, "version");
            if (method != Draw.Method)
                throw new VerifyException($"The draw result was made by the method \"{method}\", but this program uses "
                    + $"\"{Draw.Method}\". Check it with the version of the program that made it ({report.ResultVersion}).");
            string name = Text(root, "published_draw_file", "name");
            string fingerprint = Text(root, "published_draw_file", "fingerprint");
            if (fingerprint != published.Fingerprint)
                throw new VerifyException($"The draw result was made from a published draw file with the fingerprint "
                    + $"{fingerprint}, but this published draw file's fingerprint is {published.Fingerprint}. "
                    + "This isn't the published draw file it was made from.");
            report.Checked.Add($"Published draw file: fingerprint {fingerprint}, as the draw result records, and it is "
                + "exactly what the program writes, with every draw seed correct.");

            var nodes = List(Child(root, "seed"), "sources");
            if (nodes.Count != plan.Sources.Count)
                throw new VerifyException($"The draw result lists {nodes.Count} seed source(s), "
                    + $"but the published draw file names {plan.Sources.Count}.");
            var outcomes = new List<SourceOutcome>();
            for (int i = 0; i < nodes.Count; i++)
            {
                var spec = plan.Sources[i];
                string type = Text(nodes[i], "source");
                if (type != spec.Type)
                    throw new VerifyException($"Seed source {i + 1} in the draw result is {type}, "
                        + $"but in the published draw file it's {spec.Type}.");
                SourceOutcome outcome;
                try
                {
                    if (spec.Type == "manual")
                    {
                        outcomes.Add(CheckManual(spec, nodes[i], report));
                        continue;
                    }
                    var evidence = Child(nodes[i], "evidence");
                    outcome = spec.Type switch
                    {
                        "nist" => CheckNist(spec, evidence, report),
                        "bitcoin" => CheckBitcoin(spec, evidence, report),
                        "drand" => CheckDrand(spec, evidence, report),
                        "ethereum" => CheckEthereum(spec, evidence, report),
                        _ => throw new VerifyException($"Unknown seed source \"{spec.Type}\"."),
                    };
                }
                catch (SeedSourceException e)
                {
                    throw new VerifyException($"Seed: {spec.Name}: the evidence doesn't hold up: {e.Message}");
                }
                // The value written must be the one the evidence gives.
                string written = Has(nodes[i], "value") ? Text(nodes[i], "value") : null;
                if (written != outcome.Value)
                    throw new VerifyException($"Seed: {spec.Name}: the draw result gives "
                        + (written == null ? "no value" : $"the value {written}") + ", but its evidence gives "
                        + (outcome.Used ? $"the value {outcome.Value}." : $"none: {outcome.LeftOutReason}"));
                outcomes.Add(outcome);
            }
            var seed = new SharedSeed(outcomes);
            report.Checked.Add($"Seed: {seed.Combined}: the SHA-256 of the sources' values, as documented.");

            string expected = Draw.WriteResult(name, fingerprint, plan, report.ResultVersion, seed);
            if (expected != text)
                throw new VerifyException(Yaml.FirstDifference("draw result", text, expected));
            report.Checked.Add($"Draws: drew {Count(plan.Draws.Count, "draw")} again. The draw result is exactly what the "
                + "program writes, byte for byte: every value, every piece of evidence, every draw's seed and every order.");
        }

        // ---------------------------------------------------- manual draw

        // A public manual draw's numbers can't be checked from the draw
        // result: only the VEC's record of the draw shows them. What can be
        // checked is that they are written as the program writes them.
        static SourceOutcome CheckManual(SeedSourceSpec spec, YamlNode node, VerifyReport report)
        {
            string written = Text(node, "value");
            string standard = ManualDraw.Standard(written, out string problem);
            if (problem != null || standard != written)
                throw new VerifyException($"Seed: {spec.Name}: the numbers \"{written}\" aren't written as the program "
                    + "writes them: whole numbers separated by commas, with no spaces and no zeros in front.");
            report.Checked.Add($"Seed: {spec.Name}: used, {written}. Checked: written as the program writes them.");
            report.NotChecked.Add($"{spec.Name}: that {written} are the numbers drawn ({spec.Form}). "
                + "The VEC's record of the draw shows them.");
            return new SourceOutcome(spec, written, null);
        }

        // ------------------------------------------------------------ NIST

        // Replays the draw's own NIST code against a beacon that knows only
        // the pulses and certificates in the evidence. Each pulse must link
        // to the one before it (consecutive pulse numbers, and the output value
        // of the one before), so the evidence can't leave a pulse out between
        // the first and the last it holds.
        static SourceOutcome CheckNist(SeedSourceSpec spec, YamlNode n, VerifyReport report)
        {
            var pulses = new List<NistPulse>();
            if (Has(n, "previous"))
                pulses.Add(Pulse(Child(n, "previous")));
            if (Has(n, "skipped"))
                pulses.AddRange(List(n, "skipped").Select(s => Pulse(Child(s, "pulse"))));
            if (Has(n, "pulse"))
                pulses.Add(Pulse(Child(n, "pulse")));
            if (Has(n, "after_window"))
                pulses.Add(Pulse(Child(n, "after_window")));
            var pems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            // Each certificate's issuers, by the certificate's thumbprint.
            var issuers = new Dictionary<string, List<X509Certificate2>>(StringComparer.OrdinalIgnoreCase);
            if (Has(n, "certificates"))
                foreach (var c in List(n, "certificates"))
                {
                    string pem = Text(c, "pem");
                    pems[Text(c, "id")] = pem;
                    try
                    {
                        var certificate = X509Certificate2.CreateFromPem(pem);
                        var chain = new X509Certificate2Collection();
                        chain.ImportFromPem(Text(c, "issuers"));
                        issuers[certificate.Thumbprint] = chain.Cast<X509Certificate2>().ToList();
                    }
                    catch (CryptographicException e)
                    {
                        throw new VerifyException($"Seed: {spec.Name}: a certificate in the evidence can't be read: {e.Message}");
                    }
                }

            using var http = new HttpClient(new EvidenceBeacon(pulses, pems));
            var beacon = new NistBeacon(http, NistBeacon.DefaultBaseUrl, (certificate, at) =>
                NistBeacon.TrustInEvidence(certificate, issuers.GetValueOrDefault(certificate.Thumbprint), at));
            // Any time long after the window: the window is over.
            var r = beacon.GetForWindowAsync(spec.Time, TimeSpan.FromMinutes(spec.WindowMinutes), DateTimeOffset.MaxValue)
                .GetAwaiter().GetResult();

            string skipped = r.Skipped.Count == 0 ? "" : $", after skipping {Count(r.Skipped.Count, "invalid pulse")}";
            if (r.Pulse != null)
            {
                report.Checked.Add($"Seed: {spec.Name}: used, {r.Value}. Checked: pulse {r.Pulse.PulseIndex} is the first "
                    + $"valid pulse in the window{skipped} (the pulse before it is at {r.Previous.TimeStampText}), its output "
                    + "value, its link to the pulse before it, NIST's certificate and its whole chain to the root (from the "
                    + "evidence alone), and NIST's signature.");
                var root = r.Issuers[r.Pulse.CertificateId][^1];
                report.NotChecked.Add($"{spec.Name}: that NIST's certificate authority was trusted when the draw was run. "
                    + $"The evidence shows NIST's certificate chains to the root \"{root.GetNameInfo(X509NameType.SimpleName, false)}\" "
                    + $"(SHA-256 fingerprint {Convert.ToHexStringLower(SHA256.HashData(root.RawData))}); the draw checked then that "
                    + "this root was trusted. Lists of trusted roots, such as Mozilla's, show which roots were trusted when.");
            }
            else
            {
                report.Checked.Add($"Seed: {spec.Name}: left out. {r.LeftOutReason}");
                if (r.AfterWindow == null)
                    report.NotChecked.Add($"{spec.Name}: that NIST published no more pulses. The draw result can't show that "
                        + "something wasn't published; NIST's beacon (beacon.nist.gov) shows what was.");
            }
            return new SourceOutcome(spec, r.Value, r.LeftOutReason, Nist: r);
        }

        // A pulse as written in the draw result, turned back into NIST's JSON.
        static NistPulse Pulse(YamlNode p)
        {
            var json = JsonSerializer.Serialize(new
            {
                pulse = new
                {
                    uri = Text(p, "uri"),
                    version = Text(p, "version"),
                    cipherSuite = UInt(p, "cipher_suite"),
                    period = UInt(p, "period"),
                    certificateId = Text(p, "certificate_id"),
                    chainIndex = ULong(p, "chain_index"),
                    pulseIndex = ULong(p, "pulse_index"),
                    timeStamp = Text(p, "time_stamp"),
                    localRandomValue = Text(p, "local_random_value"),
                    external = new
                    {
                        sourceId = Text(p, "external", "source_id"),
                        statusCode = UInt(p, "external", "status_code"),
                        value = Text(p, "external", "value"),
                    },
                    listValues = List(p, "list_values")
                        .Select(v => new { uri = Text(v, "uri"), type = Text(v, "type"), value = Text(v, "value") }).ToArray(),
                    precommitmentValue = Text(p, "precommitment_value"),
                    statusCode = UInt(p, "status_code"),
                    signatureValue = Text(p, "signature_value"),
                    outputValue = Text(p, "output_value"),
                },
            });
            try
            {
                return NistPulse.Parse(json);
            }
            catch (SeedSourceException e)
            {
                throw new VerifyException($"A NIST pulse in the draw result can't be read: {e.Message}");
            }
        }

        // Answers like NIST's beacon, but only from the evidence.
        class EvidenceBeacon : HttpMessageHandler
        {
            readonly List<NistPulse> pulses;
            readonly Dictionary<string, string> pems;

            public EvidenceBeacon(List<NistPulse> pulses, Dictionary<string, string> pems)
            {
                this.pulses = pulses.OrderBy(p => p.TimeStamp).ToList();
                this.pems = pems;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                // .../pulse/time/[next/|previous/]{milliseconds}, or .../certificate/{id}
                var parts = request.RequestUri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
                string body = null;
                if (parts[^2] == "certificate")
                    pems.TryGetValue(parts[^1], out body);
                else
                {
                    var t = DateTimeOffset.FromUnixTimeMilliseconds(long.Parse(parts[^1], CultureInfo.InvariantCulture));
                    body = (parts[^2] switch
                    {
                        "next" => pulses.FirstOrDefault(p => p.TimeStamp > t),
                        "previous" => pulses.LastOrDefault(p => p.TimeStamp < t),
                        _ => pulses.FirstOrDefault(p => p.TimeStamp >= t),
                    })?.Json;
                }
                return Task.FromResult(body == null
                    ? new HttpResponseMessage(HttpStatusCode.NotFound)
                    : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
            }
        }

        // --------------------------------------------------------- Bitcoin

        static SourceOutcome CheckBitcoin(SeedSourceSpec spec, YamlNode b, VerifyReport report)
        {
            int blocksOnTop = Int(b, "blocks_on_top");
            if (blocksOnTop != BitcoinBlock.DefaultBlocksOnTop)
                throw new VerifyException($"Seed: {spec.Name}: the draw result has {blocksOnTop} blocks on top, "
                    + $"but the draw waits for {BitcoinBlock.DefaultBlocksOnTop}.");
            var headers = List(b, "headers").Select(h =>
            {
                var header = BitcoinHeader.Parse(Int(h, "height"), Text(h, "header"));
                if (header.Hash != Text(h, "hash"))
                    throw new VerifyException($"Seed: {spec.Name}: block {header.Height}'s header doesn't give the hash written for it.");
                return header;
            }).ToList();
            var heights = Enumerable.Range(spec.Height - 1, blocksOnTop + 2).ToList();
            if (!headers.Select(h => h.Height).SequenceEqual(heights))
                throw new VerifyException($"Seed: {spec.Name}: the draw result must hold the headers of blocks "
                    + $"{heights[0]} to {heights[^1]}, in order.");
            BitcoinBlock.CheckChain(headers);
            var block = headers.Single(h => h.Height == spec.Height);
            report.Checked.Add($"Seed: {spec.Name}: used, {block.Hash}. Checked: the hashes, links and proof of work "
                + $"of blocks {heights[0]} to {heights[^1]} ({blocksOnTop} on top).");
            report.NotChecked.Add($"{spec.Name}: that it is still in Bitcoin's main chain. Any block explorer shows "
                + $"block {spec.Height}'s hash.");
            return new SourceOutcome(spec, block.Hash, null,
                Bitcoin: new BitcoinBlockResult(spec.Height, block, blocksOnTop, headers, List(b, "providers").Select(Scalar).ToArray()));
        }

        // ----------------------------------------------------------- drand

        static SourceOutcome CheckDrand(SeedSourceSpec spec, YamlNode d, VerifyReport report)
        {
            ulong round = ULong(d, "round");
            ulong expected = Drand.RoundAt(spec.Time);
            if (round != expected)
                throw new VerifyException($"Seed: {spec.Name}: the draw result uses round {round}, but the first round at or "
                    + $"after the time is {expected}.");
            string signature = Text(d, "signature"), randomness = Text(d, "randomness");
            string problem = Drand.Problem(round, signature, randomness);
            if (problem != null)
                throw new VerifyException($"Seed: {spec.Name}: round {round} isn't valid: {problem}");
            report.Checked.Add($"Seed: {spec.Name}: used, {randomness}. Checked: round {round} is the first at or after "
                + "the time, the League of Entropy's signature on it, and randomness = SHA-256(signature).");
            return new SourceOutcome(spec, randomness, null,
                Drand: new DrandRound(round, Drand.TimeOf(round), signature, randomness, Text(d, "relay")));
        }

        // -------------------------------------------------------- Ethereum

        static SourceOutcome CheckEthereum(SeedSourceSpec spec, YamlNode e, VerifyReport report)
        {
            EthereumHeader Header(string name)
            {
                var h = Child(e, name);
                var fields = ((Child(h, "header") as YamlMappingNode)
                        ?? throw new VerifyException($"Seed: {spec.Name}: the {name} block's header isn't in the expected form."))
                    .Children.Select(kv => (Scalar(kv.Key), Scalar(kv.Value))).ToList();
                if (fields.Count < 16 || !fields.Select(f => f.Item1).SequenceEqual(EthereumHeader.FieldOrder.Take(fields.Count)))
                    throw new VerifyException($"Seed: {spec.Name}: the {name} block's header fields aren't in Ethereum's order.");
                var header = EthereumHeader.FromFields(fields, Text(h, "hash"));
                string hash;
                try
                {
                    hash = header.ComputeHash();
                }
                catch (FormatException)
                {
                    throw new VerifyException($"Seed: {spec.Name}: the {name} block's header has a field that isn't hexadecimal.");
                }
                if (hash != header.GivenHash)
                    throw new VerifyException($"Seed: {spec.Name}: the {name} block's header doesn't give the hash written for it.");
                return header;
            }
            var previous = Header("previous");
            var block = Header("block");
            var next = Header("next");
            if (block.ParentHash != previous.GivenHash || next.ParentHash != block.GivenHash
                || block.Number != previous.Number + 1 || next.Number != block.Number + 1)
                throw new VerifyException($"Seed: {spec.Name}: the three blocks don't link in a chain.");
            long t = (spec.Time.ToUnixTimeMilliseconds() + 999) / 1000;
            if (previous.Timestamp >= t || block.Timestamp < t)
                throw new VerifyException($"Seed: {spec.Name}: block {block.Number} isn't the first at or after the time.");
            report.Checked.Add($"Seed: {spec.Name}: used, {next.PrevRandao}. Checked: block {block.Number} is the first at "
                + $"or after the time, the three headers' hashes and links, and the value is block {next.Number}'s prevRandao.");
            report.NotChecked.Add($"{spec.Name}: that block {next.Number} was finalized. Any Ethereum block explorer "
                + $"shows block {next.Number}'s hash and whether it's finalized.");
            return new SourceOutcome(spec, next.PrevRandao, null,
                Ethereum: new EthereumResult(spec.Time, previous, block, next, List(e, "providers").Select(Scalar).ToArray()));
        }

        // ------------------------------------------------------- the file

        static bool Has(YamlNode node, string key) => Yaml.Has(node, key);
        static YamlNode Child(YamlNode node, params string[] path) => Yaml.Child(node, path);
        static string Scalar(YamlNode node) => Yaml.Scalar(node);
        static string Text(YamlNode node, params string[] path) => Yaml.Str(node, path);
        static List<YamlNode> List(YamlNode node, string key) => Yaml.Seq(node, key);
        static int Int(YamlNode n, params string[] path) => Yaml.Int(n, path);
        static uint UInt(YamlNode n, params string[] path) => Yaml.UInt(n, path);
        static ulong ULong(YamlNode n, params string[] path) => Yaml.ULong(n, path);

        static string Count(int n, string thing) => $"{n:N0} {thing}{(n == 1 ? "" : "s")}";
    }
}
