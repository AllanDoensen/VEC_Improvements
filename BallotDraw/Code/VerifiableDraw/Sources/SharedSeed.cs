using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using VerifiableDraw;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace VerifiableDraw.Sources
{
    // One seed source as named in the published draw file. NIST, drand,
    // Ethereum and a public manual draw are named by a time (TimeText, as
    // written in the published draw file: ISO 8601 with its offset, such as
    // 2026-04-10T13:00:00+10:00); only NIST has a window. Bitcoin is named by
    // a block height. A manual draw also has Form: the VEC's description of
    // the draw, recorded but not read by the program.
    public record SeedSourceSpec(string Type, string TimeText, DateTimeOffset Time, int WindowMinutes, int Height = 0,
                                 string Form = null)
    {
        public static SeedSourceSpec Nist(string timeText, DateTimeOffset time, int windowMinutes = DefaultWindowMinutes) =>
            new("nist", timeText, time, windowMinutes);

        public static SeedSourceSpec Bitcoin(int height) => new("bitcoin", null, default, 0, height);

        public static SeedSourceSpec AtTime(string type, string timeText, DateTimeOffset time) =>
            new(type, timeText, time, 0);

        // How the source is described in messages, e.g. "nist at 2026-11-09T12:30:00+11:00".
        public string Name => Type switch
        {
            "bitcoin" => $"bitcoin block {Height}",
            "manual" => $"manual draw at {TimeText}",
            _ => $"{Type} at {TimeText}",
        };

        // The source's line in the text that is hashed into the shared seed.
        public string HashedLine(string value) => Type switch
        {
            "bitcoin" => $"bitcoin {Height} {value ?? "none"}",
            "nist" => $"nist {TimeText} {WindowMinutes} {value ?? "none"}",
            _ => $"{Type} {TimeText} {value ?? "none"}",
        };

        public const int DefaultWindowMinutes = 15;

        // A time as the published draw file writes it: ISO 8601, to the second,
        // with its offset from UTC, such as 2026-04-10T13:00:00+10:00.
        public static string FormatTime(DateTimeOffset time) =>
            time.ToString("yyyy-MM-dd'T'HH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture);

        // The fixed order of the sources. manual is last, so adding it changed
        // no seed made without it.
        public static readonly string[] Types = { "nist", "bitcoin", "drand", "ethereum", "manual" };

        // ISO 8601, to the second, with "Z" or an offset such as "+11:00". A
        // time without a zone is refused: it would mean different times on
        // different computers.
        public static bool TryParseTime(string text, out DateTimeOffset time)
        {
            time = default;
            if (!Regex.IsMatch(text, @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(:\d{2}(\.\d+)?)?(Z|[+-]\d{2}:\d{2})$"))
                return false;
            return DateTimeOffset.TryParse(text, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out time);
        }
    }

    // A public manual draw's numbers, as typed in after the draw: whole
    // numbers separated by commas. The VEC decides the form of the draw (how
    // many numbers, from what range) and the program doesn't check it. The
    // program only writes the numbers one way, so that the same numbers
    // always give the same seed however they were typed: no spaces, and no
    // zeros in front ("07, 23" is written "7,23").
    public static class ManualDraw
    {
        public static string Standard(string text, out string problem)
        {
            problem = null;
            var numbers = new List<string>();
            foreach (var part in (text ?? "").Split(','))
            {
                var n = part.Trim(' ');
                if (n.Length == 0 || !n.All(c => c >= '0' && c <= '9'))
                {
                    problem = $"\"{text}\" isn't whole numbers separated by commas, such as 7, 23, 31.";
                    return null;
                }
                n = n.TrimStart('0');
                numbers.Add(n.Length == 0 ? "0" : n);
            }
            return string.Join(",", numbers);
        }
    }

    // What one source gave: its value, or the reason it was left out, and
    // the evidence either way.
    public record SourceOutcome(SeedSourceSpec Spec, string Value, string LeftOutReason,
                                NistWindowResult Nist = null, BitcoinBlockResult Bitcoin = null,
                                DrandRound Drand = null, EthereumResult Ethereum = null)
    {
        public bool Used => Value != null;
    }

    // The seed for a draw, made from the sources named in the published draw file.
    //
    // Each source gives a value. A public manual draw's numbers are typed in
    // by the person running the draw; the draw can't go ahead without them.
    // A NIST source with no valid value within
    // its window (15 minutes after its time, unless the draw request says otherwise)
    // is left out, and the seed is made from the rest. Bitcoin has no window:
    // its block always comes, so the draw waits for it. drand and Ethereum
    // have no window either: their values for a time can't change, so the
    // draw waits for them too. At least one source must give a value.
    //
    // The shared seed is the SHA-256 of this text, as UTF-8, with the lines
    // joined by "\n" and no newline at the end:
    //
    //   VerifiableDraw seed v1
    //   nist <time as in the published draw file> <window in minutes> <value, or "none">
    //   bitcoin <block height> <block hash>
    //   drand <time as in the published draw file> <randomness>
    //   ethereum <time as in the published draw file> <RANDAO value>
    //   manual <time as in the published draw file> <the numbers, as ManualDraw writes them>
    //   ... one line per source, in this fixed order; at most one of each
    //
    // Anyone can check it with a standard tool, for example:
    //   printf 'VerifiableDraw seed v1\nnist 2026-11-09T12:30:00+11:00 15 4811...' | sha256sum
    public class SharedSeed
    {
        public const string Label = "VerifiableDraw seed v1";

        public List<SourceOutcome> Sources { get; }
        public string HashedText { get; }
        public string Combined { get; }

        public SharedSeed(List<SourceOutcome> sources)
        {
            if (!sources.Any(s => s.Used))
                throw new SeedSourceException("Every seed source was left out, so there is no seed to draw with:\n  "
                    + string.Join("\n  ", sources.Select(s => $"{s.Spec.Name}: {s.LeftOutReason}")));
            Sources = sources;
            HashedText = string.Join("\n", new[] { Label }.Concat(sources.Select(s => s.Spec.HashedLine(s.Value))));
            Combined = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(HashedText)));
        }

        // Gets and checks every source's value, then combines them. now is
        // the current time, which decides whether a NIST window is over.
        // manualNumbers are a public manual draw's numbers, as typed in.
        public static async Task<SharedSeed> GetAsync(List<SeedSourceSpec> specs, NistBeacon nist, BitcoinBlock bitcoin,
                                                      DateTimeOffset now, Drand drand = null, Ethereum ethereum = null,
                                                      string manualNumbers = null)
        {
            var outcomes = new List<SourceOutcome>();
            foreach (var spec in specs)
            {
                switch (spec.Type)
                {
                    case "nist":
                        var n = await nist.GetForWindowAsync(spec.Time, TimeSpan.FromMinutes(spec.WindowMinutes), now);
                        outcomes.Add(new SourceOutcome(spec, n.Value, n.LeftOutReason, Nist: n));
                        break;
                    case "bitcoin":
                        var b = await bitcoin.GetBlockAtHeightAsync(spec.Height);
                        outcomes.Add(new SourceOutcome(spec, b.Value, null, Bitcoin: b));
                        break;
                    case "drand":
                        var d = await (drand ?? throw new ArgumentNullException(nameof(drand))).GetRoundAtOrAfterAsync(spec.Time, now);
                        outcomes.Add(new SourceOutcome(spec, d.Randomness, null, Drand: d));
                        break;
                    case "ethereum":
                        var e = await (ethereum ?? throw new ArgumentNullException(nameof(ethereum))).GetAtOrAfterAsync(spec.Time);
                        outcomes.Add(new SourceOutcome(spec, e.Value, null, Ethereum: e));
                        break;
                    case "manual":
                        if (manualNumbers == null)
                            throw new SeedSourceException("The published draw file names a public manual draw, so its numbers "
                                + "are needed: give them with --manual, as announced at the draw, separated by commas.");
                        var numbers = ManualDraw.Standard(manualNumbers, out string problem);
                        if (problem != null)
                            throw new SeedSourceException($"The manual draw's numbers {problem}");
                        outcomes.Add(new SourceOutcome(spec, numbers, null));
                        break;
                    default:
                        throw new ArgumentException($"Unknown seed source type \"{spec.Type}\".");
                }
            }
            return new SharedSeed(outcomes);
        }

        // Writes the seed and the evidence for every source into the draw
        // result, under seed. Everything a person needs to check each value
        // without the source's website is here: NIST's pulses and certificates
        // with their whole chains,
        // Bitcoin's block headers, drand's round and Ethereum's blocks. A manual
        // draw has no evidence here: its numbers are checked against the VEC's
        // record of the draw.
        public void WriteEvidence(Action<string> line)
        {
            line($"  combined: {TextRules.Q(Combined)}");
            line("  hashed_text: |-");
            foreach (var text in HashedText.Split('\n'))
                line("    " + text);
            line("  sources:");
            foreach (var s in Sources)
            {
                line($"    - source: {TextRules.Q(s.Spec.Type)}");
                if (s.Spec.Type == "bitcoin")
                    line($"      height: {s.Spec.Height}");
                else
                {
                    line($"      time: {TextRules.Q(s.Spec.TimeText)}");
                    if (s.Spec.Type == "nist")
                        line($"      window_minutes: {s.Spec.WindowMinutes}");
                    if (s.Spec.Type == "manual")
                        line($"      form: {TextRules.Q(s.Spec.Form)}");
                }
                line($"      used: {(s.Used ? "true" : "false")}");
                if (s.Used)
                    line($"      value: {TextRules.Q(s.Value)}");
                else
                    line($"      left_out: {TextRules.Q(s.LeftOutReason)}");
                if (s.Nist != null)
                    WriteNist(line, s.Nist);
                if (s.Bitcoin != null)
                    WriteBitcoin(line, s.Bitcoin);
                if (s.Drand != null)
                    WriteDrand(line, s.Drand);
                if (s.Ethereum != null)
                    WriteEthereum(line, s.Ethereum);
            }
        }

        static void WriteNist(Action<string> line, NistWindowResult n)
        {
            const string h = "        ", i = h + "  ";
            line("      evidence:");
            if (n.Previous != null)
            {
                line(h + "previous:");
                WritePulse(line, i, n.Previous);
            }
            if (n.Skipped.Count > 0)
            {
                line(h + "skipped:");
                foreach (var (pulse, reason) in n.Skipped)
                {
                    line($"{i}- reason: {TextRules.Q(reason)}");
                    line($"{i}  pulse:");
                    WritePulse(line, i + "    ", pulse);
                }
            }
            if (n.Pulse != null)
            {
                line(h + "pulse:");
                WritePulse(line, i, n.Pulse);
            }
            if (n.AfterWindow != null)
            {
                line(h + "after_window:");
                WritePulse(line, i, n.AfterWindow);
            }
            if (n.Certificates.Count > 0)
            {
                line(h + "certificates:");
                foreach (var (id, certificate) in n.Certificates.OrderBy(c => c.Key, StringComparer.Ordinal))
                {
                    line($"{i}- id: {TextRules.Q(id)}");
                    line($"{i}  pem: |");
                    foreach (var pemLine in certificate.ExportCertificatePem().Split('\n'))
                        line($"{i}    {pemLine.TrimEnd('\r')}");
                    // The certificates that issued it, up to and including the
                    // root, so that verify can check the whole chain without
                    // this computer's trusted certificate authorities.
                    if (n.Issuers == null || !n.Issuers.TryGetValue(id, out var issuers) || issuers == null || issuers.Count == 0)
                        throw new InvalidOperationException($"No issuers recorded for NIST's certificate {id}.");
                    line($"{i}  issuers: |");
                    foreach (var issuer in issuers)
                        foreach (var pemLine in issuer.ExportCertificatePem().Split('\n'))
                            line($"{i}    {pemLine.TrimEnd('\r')}");
                }
            }
        }

        // Every field of a pulse, exactly as NIST published it.
        static void WritePulse(Action<string> line, string i, NistPulse p)
        {
            line($"{i}uri: {TextRules.Q(p.Uri)}");
            line($"{i}version: {TextRules.Q(p.Version)}");
            line($"{i}cipher_suite: {p.CipherSuite}");
            line($"{i}period: {p.Period}");
            line($"{i}certificate_id: {TextRules.Q(p.CertificateId)}");
            line($"{i}chain_index: {p.ChainIndex}");
            line($"{i}pulse_index: {p.PulseIndex}");
            line($"{i}time_stamp: {TextRules.Q(p.TimeStampText)}");
            line($"{i}local_random_value: {TextRules.Q(p.LocalRandomValue)}");
            line($"{i}external:");
            line($"{i}  source_id: {TextRules.Q(p.ExternalSourceId)}");
            line($"{i}  status_code: {p.ExternalStatusCode}");
            line($"{i}  value: {TextRules.Q(p.ExternalValue)}");
            line($"{i}list_values:");
            foreach (var v in p.ListValues)
            {
                line($"{i}  - type: {TextRules.Q(v.Type)}");
                line($"{i}    uri: {TextRules.Q(v.Uri)}");
                line($"{i}    value: {TextRules.Q(v.Value)}");
            }
            line($"{i}precommitment_value: {TextRules.Q(p.PrecommitmentValue)}");
            line($"{i}status_code: {p.StatusCode}");
            line($"{i}signature_value: {TextRules.Q(p.SignatureValue)}");
            line($"{i}output_value: {TextRules.Q(p.OutputValue)}");
        }

        static void WriteBitcoin(Action<string> line, BitcoinBlockResult b)
        {
            line("      evidence:");
            line("        block:");
            line($"          height: {b.Block.Height}");
            line($"          hash: {TextRules.Q(b.Block.Hash)}");
            line($"          time: {TextRules.Q(Utc(b.Block.Time))}");
            line($"        blocks_on_top: {b.BlocksOnTop}");
            line("        providers:");
            foreach (var provider in b.Sources)
                line($"          - {TextRules.Q(provider)}");
            line("        headers:");
            foreach (var h in b.Headers)
            {
                line($"          - height: {h.Height}");
                line($"            hash: {TextRules.Q(h.Hash)}");
                line($"            header: {TextRules.Q(Convert.ToHexStringLower(h.Raw))}");
            }
        }

        static void WriteDrand(Action<string> line, DrandRound d)
        {
            line("      evidence:");
            line($"        chain_hash: {TextRules.Q(VerifiableDraw.Sources.Drand.ChainHash)}");
            line($"        scheme: {TextRules.Q(VerifiableDraw.Sources.Drand.Scheme)}");
            line($"        public_key: {TextRules.Q(VerifiableDraw.Sources.Drand.PublicKey)}");
            line($"        genesis_time: {VerifiableDraw.Sources.Drand.GenesisTime}");
            line($"        period_seconds: {VerifiableDraw.Sources.Drand.Period}");
            line($"        round: {d.Round}");
            line($"        round_time: {TextRules.Q(Utc(d.Time.ToUnixTimeSeconds()))}");
            line($"        signature: {TextRules.Q(d.Signature)}");
            line($"        randomness: {TextRules.Q(d.Randomness)}");
            line($"        relay: {TextRules.Q(d.Relay)}");
        }

        static void WriteEthereum(Action<string> line, EthereumResult e)
        {
            line("      evidence:");
            line("        providers:");
            foreach (var provider in e.Providers)
                line($"          - {TextRules.Q(provider)}");
            foreach (var (name, header) in new[] { ("previous", e.Previous), ("block", e.Block), ("next", e.Next) })
            {
                line($"        {name}:");
                line($"          number: {header.Number}");
                line($"          hash: {TextRules.Q(header.GivenHash)}");
                line($"          time: {TextRules.Q(Utc(header.Timestamp))}");
                line("          header:");
                foreach (var (field, value) in header.Fields)
                    line($"            {field}: {TextRules.Q(value)}");
            }
        }

        static string Utc(long seconds) =>
            DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
    }
}
