using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using VerifiableDraw.Sources;

namespace VerifiableDraw
{
    // Something in the files that doesn't hold up.
    public class VerifyException : Exception
    {
        public VerifyException(string message) : base(message) { }
    }

    // What verify found. Failure is null if the output is verified.
    public class VerifyReport
    {
        public List<string> Checked { get; } = new();
        public List<string> NotChecked { get; } = new();
        public string OutputVersion { get; set; }
        public string Failure { get; set; }
        public bool Verified => Failure == null;
    }

    // Checks a published output file against its input file, without any
    // seed source's website.
    //
    // It rebuilds each source's result from the evidence in the output file
    // and checks it with the same code the draw uses: NIST's pulses (replayed
    // through the draw's own NIST code, from the evidence alone), Bitcoin's
    // headers, drand's signature and Ethereum's headers. It combines the
    // values into the shared seed, draws every seat again, and writes the
    // output file again. The result must be the published file, byte for
    // byte. So every value, every piece of evidence and every ballot in it
    // is exactly what the program makes from that evidence and that input.
    //
    // What the evidence can't show is listed in NotChecked: for example,
    // that an Ethereum block was finalized. Anyone can look those up.
    public static class Verify
    {
        // trustCheck decides whether NIST's certificate is trusted at a time,
        // as NistBeacon's does. Tests replace it; normally leave it out.
        public static VerifyReport Run(byte[] input, byte[] output,
                                       Func<X509Certificate2, DateTimeOffset, string> trustCheck = null)
        {
            var report = new VerifyReport();
            try
            {
                Check(input, output, trustCheck ?? NistBeacon.CertificateTrustProblem, report);
            }
            catch (Exception e) when (e is VerifyException || e is SeedSourceException)
            {
                report.Failure = e.Message;
            }
            return report;
        }

        static void Check(byte[] input, byte[] output, Func<X509Certificate2, DateTimeOffset, string> trustCheck,
                          VerifyReport report)
        {
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(output);
            }
            catch (DecoderFallbackException)
            {
                throw new VerifyException("The output file isn't UTF-8 text.");
            }
            if (text.StartsWith('﻿'))
                throw new VerifyException("The output file starts with a byte order mark, which the program never writes. "
                    + "It has been changed since it was made, perhaps by an editor.");
            if (text.Contains('\r'))
                throw new VerifyException("The output file has Windows line endings (CR LF), which the program never writes. "
                    + "It has been changed since it was made, perhaps when it was copied.");

            YamlNode root;
            try
            {
                var stream = new YamlStream();
                stream.Load(new System.IO.StringReader(text));
                root = stream.Documents.Single().RootNode;
            }
            catch (Exception e) when (e is YamlException || e is InvalidOperationException)
            {
                throw new VerifyException($"The output file isn't a YAML file the program could have written: {e.Message}");
            }

            var draw = Child(root, "draw");
            string method = Text(draw, "method");
            report.OutputVersion = Text(draw, "version");
            if (method != Draw.Method)
                throw new VerifyException($"The output was made by the method \"{method}\", but this program uses \"{Draw.Method}\". "
                    + $"Check it with the version of the program that made it ({report.OutputVersion}).");
            string inputFileName = Text(draw, "input", "file");
            string inputSha256 = Text(draw, "input", "sha256");

            var check = InputCheck.Run(input);
            if (!check.Ok)
                throw new VerifyException($"The input file has {check.Errors.Count()} error(s), so it can't have been drawn: "
                    + check.Errors.First());
            if (check.Sha256 != inputSha256)
                throw new VerifyException($"The input file's SHA-256 is {check.Sha256}, but the output was drawn from a file "
                    + $"with SHA-256 {inputSha256}. This isn't the input file it was drawn from.");
            report.Checked.Add($"Input: SHA-256 {check.Sha256}, as the output records, and it passes every input check.");

            var seedNode = Child(draw, "seed");
            SharedSeed sharedSeed = null;
            string combined;
            if (!Has(seedNode, "sources"))
            {
                combined = Text(seedNode, "combined");
                if (check.SeedSources != null)
                    throw new VerifyException("The output was drawn with a seed given directly (--seed), not from the seed "
                        + "sources the input file names. It isn't the result of the draw the input file sets out.");
                try
                {
                    if (Draw.NormaliseSeed(combined) != combined)
                        throw new VerifyException("The output's seed isn't written the way the program writes it.");
                }
                catch (ArgumentException e)
                {
                    throw new VerifyException($"The output's seed isn't valid. {e.Message}");
                }
                report.NotChecked.Add("Where the seed came from: the input file names no seed sources, so the seed "
                    + "was given directly (--seed), and the output has no evidence for it.");
            }
            else
            {
                if (check.SeedSources == null)
                    throw new VerifyException("The output lists seed sources, but the input file names none.");
                var nodes = List(seedNode, "sources");
                if (nodes.Count != check.SeedSources.Count)
                    throw new VerifyException($"The output lists {nodes.Count} seed source(s), "
                        + $"but the input file names {check.SeedSources.Count}.");
                var outcomes = new List<SourceOutcome>();
                for (int i = 0; i < nodes.Count; i++)
                {
                    var spec = check.SeedSources[i];
                    string type = Text(nodes[i], "type");
                    if (type != spec.Type)
                        throw new VerifyException($"Seed source {i + 1} in the output is {type}, "
                            + $"but in the input file it's {spec.Type}.");
                    SourceOutcome outcome;
                    try
                    {
                        outcome = spec.Type switch
                        {
                            "nist" => CheckNist(spec, Child(nodes[i], "nist"), trustCheck, report),
                            "bitcoin" => CheckBitcoin(spec, Child(nodes[i], "bitcoin"), report),
                            "drand" => CheckDrand(spec, Child(nodes[i], "drand"), report),
                            "ethereum" => CheckEthereum(spec, Child(nodes[i], "ethereum"), report),
                            _ => throw new VerifyException($"Unknown seed source type \"{spec.Type}\"."),
                        };
                    }
                    catch (SeedSourceException e)
                    {
                        throw new VerifyException($"Seed: {spec.Name}: the evidence doesn't hold up: {e.Message}");
                    }
                    // The value written must be the one the evidence gives.
                    string written = Has(nodes[i], "value") ? Text(nodes[i], "value") : null;
                    if (written != outcome.Value)
                        throw new VerifyException($"Seed: {spec.Name}: the output gives "
                            + (written == null ? "no value" : $"the value {written}") + ", but its evidence gives "
                            + (outcome.Used ? $"the value {outcome.Value}." : $"none: {outcome.LeftOutReason}"));
                    outcomes.Add(outcome);
                }
                sharedSeed = new SharedSeed(outcomes);
                combined = sharedSeed.Combined;
                report.Checked.Add($"Seed: combined, {combined}: the SHA-256 of the sources' values, as documented.");
            }

            string expected = Draw.WriteOutput(inputFileName, inputSha256, combined, report.OutputVersion, check.Seats, sharedSeed);
            if (expected != text)
                throw new VerifyException(FirstDifference(text, expected));
            int districts = check.Seats.Count(s => !s.IsRegion), regions = check.Seats.Count(s => s.IsRegion);
            string seats = string.Join(" and ", new[] { (districts, "district"), (regions, "region") }
                .Where(x => x.Item1 > 0).Select(x => Count(x.Item1, x.Item2)));
            report.Checked.Add($"Ballots: drew {seats} again. "
                + "The output file is exactly what the program writes, byte for byte: every value, every piece of "
                + "evidence, every seat seed and every ballot.");
        }

        // ------------------------------------------------------------ NIST

        // Replays the draw's own NIST code against a beacon that knows only
        // the pulses and certificates in the evidence. Each pulse must link
        // to the one before it (consecutive pulse numbers, and the output value
        // of the one before), so the evidence can't leave a pulse out between
        // the first and the last it holds.
        static SourceOutcome CheckNist(SeedSourceSpec spec, YamlNode n, Func<X509Certificate2, DateTimeOffset, string> trustCheck,
                                       VerifyReport report)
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
            if (Has(n, "certificates"))
                foreach (var c in List(n, "certificates"))
                    pems[Text(c, "id")] = Text(c, "pem");

            using var http = new HttpClient(new EvidenceBeacon(pulses, pems));
            var beacon = new NistBeacon(http, NistBeacon.DefaultBaseUrl, trustCheck);
            // Any time long after the window: the window is over.
            var r = beacon.GetForWindowAsync(spec.Time, TimeSpan.FromMinutes(spec.WindowMinutes), DateTimeOffset.MaxValue)
                .GetAwaiter().GetResult();

            string skipped = r.Skipped.Count == 0 ? "" : $", after skipping {Count(r.Skipped.Count, "invalid pulse")}";
            if (r.Pulse != null)
            {
                report.Checked.Add($"Seed: {spec.Name}: used, {r.Value}. Checked: pulse {r.Pulse.PulseIndex} is the first "
                    + $"valid pulse in the window{skipped} (the pulse before it is at {r.Previous.TimeStampText}), its output "
                    + "value, its link to the pulse before it, NIST's certificate and NIST's signature.");
                report.NotChecked.Add($"{spec.Name}: NIST's certificate is checked against this computer's trusted certificate "
                    + "authorities, which may differ from computer to computer.");
            }
            else
            {
                report.Checked.Add($"Seed: {spec.Name}: left out. {r.LeftOutReason}");
                if (r.AfterWindow == null)
                    report.NotChecked.Add($"{spec.Name}: that NIST published no more pulses. The output can't show that "
                        + "something wasn't published; NIST's beacon (beacon.nist.gov) shows what was.");
            }
            return new SourceOutcome(spec, r.Value, r.LeftOutReason, Nist: r);
        }

        // A pulse as written in the output, turned back into NIST's JSON.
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
                throw new VerifyException($"A NIST pulse in the output can't be read: {e.Message}");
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
                throw new VerifyException($"Seed: {spec.Name}: the output has {blocksOnTop} blocks on top, "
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
                throw new VerifyException($"Seed: {spec.Name}: the output must hold the headers of blocks "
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
                throw new VerifyException($"Seed: {spec.Name}: the output uses round {round}, but the first round at or "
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

        // Says where the output file first differs from what the program writes.
        static string FirstDifference(string actual, string expected)
        {
            var a = actual.Split('\n');
            var x = expected.Split('\n');
            int i = 0;
            while (i < a.Length && i < x.Length && a[i] == x[i])
                i++;
            string Shown(string[] lines) => i < lines.Length ? lines[i] : "(end of file)";
            return $"The output file isn't what the program writes from this input and this evidence. "
                + $"They differ from line {i + 1}:\n  in the file: {Shown(a)}\n  expected:    {Shown(x)}";
        }

        static bool Has(YamlNode node, string key) =>
            node is YamlMappingNode m && m.Children.ContainsKey(new YamlScalarNode(key));

        static YamlNode Child(YamlNode node, params string[] path)
        {
            foreach (var key in path)
            {
                if (node is not YamlMappingNode m || !m.Children.TryGetValue(new YamlScalarNode(key), out var child))
                    throw new VerifyException($"The output file has no \"{key}\" where the program writes one.");
                node = child;
            }
            return node;
        }

        static string Scalar(YamlNode node) =>
            node is YamlScalarNode s ? s.Value ?? "" : throw new VerifyException("The output file has a list or section where the program writes a value.");

        static string Text(YamlNode node, params string[] path) => Scalar(Child(node, path));

        static List<YamlNode> List(YamlNode node, string key) =>
            Child(node, key) is YamlSequenceNode s ? s.Children.ToList()
                : throw new VerifyException($"The output file's \"{key}\" isn't a list.");

        static T Number<T>(YamlNode node, string[] path, Func<string, T> parse)
        {
            string text = Text(node, path);
            try
            {
                return parse(text);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw new VerifyException($"The output file's \"{path[^1]}\" is \"{text}\", which isn't a number in range.");
            }
        }

        static int Int(YamlNode n, params string[] path) => Number(n, path, s => int.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture));
        static uint UInt(YamlNode n, params string[] path) => Number(n, path, s => uint.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture));
        static ulong ULong(YamlNode n, params string[] path) => Number(n, path, s => ulong.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture));

        static string Count(int n, string thing) => $"{n:N0} {thing}{(n == 1 ? "" : "s")}";
    }
}
