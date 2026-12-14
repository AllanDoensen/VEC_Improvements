using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace VerifiableDraw.Sources
{
    // One seed source as named in the input file's seed section. NIST,
    // drand and Ethereum are named by a time (TimeText, as written in the
    // file); only NIST has a window. Bitcoin is named by a block height.
    public record SeedSourceSpec(string Type, string TimeText, DateTimeOffset Time, int WindowMinutes, int Height = 0)
    {
        public static SeedSourceSpec Nist(string timeText, DateTimeOffset time, int windowMinutes = DefaultWindowMinutes) =>
            new("nist", timeText, time, windowMinutes);

        public static SeedSourceSpec Bitcoin(int height) => new("bitcoin", null, default, 0, height);

        public static SeedSourceSpec AtTime(string type, string timeText, DateTimeOffset time) =>
            new(type, timeText, time, 0);

        // How the source is described in messages, e.g. "nist at 2026-11-09T12:30:00+11:00".
        public string Name => Type == "bitcoin" ? $"bitcoin block {Height}" : $"{Type} at {TimeText}";

        // The source's line in the text that is hashed into the shared seed.
        public string HashedLine(string value) => Type switch
        {
            "bitcoin" => $"bitcoin {Height} {value ?? "none"}",
            "nist" => $"nist {TimeText} {WindowMinutes} {value ?? "none"}",
            _ => $"{Type} {TimeText} {value ?? "none"}",
        };

        public const int DefaultWindowMinutes = 15;

        public static readonly string[] Types = { "nist", "bitcoin", "drand", "ethereum" };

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

    // What one source gave: its value, or the reason it was left out, and
    // the evidence either way.
    public record SourceOutcome(SeedSourceSpec Spec, string Value, string LeftOutReason,
                                NistWindowResult Nist = null, BitcoinBlockResult Bitcoin = null,
                                DrandRound Drand = null, EthereumResult Ethereum = null)
    {
        public bool Used => Value != null;
    }

    // The shared seed for a draw, made from the sources named in the input file.
    //
    // Each source gives a value. A NIST source with no valid value within
    // its window (15 minutes after its time, unless the file says otherwise)
    // is left out, and the seed is made from the rest. Bitcoin has no window:
    // its block always comes, so the draw waits for it. drand and Ethereum
    // have no window either: their values for a time can't change, so the
    // draw waits for them too. At least one source must give a value.
    //
    // The shared seed is the SHA-256 of this text, as UTF-8, with the lines
    // joined by "\n" and no newline at the end:
    //
    //   VerifiableDraw seed v1
    //   nist <time as written in the file> <window in minutes> <value, or "none">
    //   bitcoin <block height> <block hash>
    //   drand <time as written in the file> <randomness>
    //   ethereum <time as written in the file> <RANDAO value>
    //   ... one line per source, in the file's order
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
        public static async Task<SharedSeed> GetAsync(List<SeedSourceSpec> specs, NistBeacon nist, BitcoinBlock bitcoin,
                                                      DateTimeOffset now, Drand drand = null, Ethereum ethereum = null)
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
                    default:
                        throw new ArgumentException($"Unknown seed source type \"{spec.Type}\".");
                }
            }
            return new SharedSeed(outcomes);
        }

        // Writes the seed and the evidence for every source into the output
        // file, under draw.seed. Everything a person needs to check each value
        // without the source's website is here: NIST's pulses and certificates,
        // and Bitcoin's block headers.
        public void WriteEvidence(Action<string> line)
        {
            line($"    combined: {Draw.Q(Combined)}");
            line("    hashed_text: |-");
            foreach (var text in HashedText.Split('\n'))
                line("      " + text);
            line("    sources:");
            foreach (var s in Sources)
            {
                line($"      - type: {Draw.Q(s.Spec.Type)}");
                if (s.Spec.Type == "bitcoin")
                    line($"        height: {s.Spec.Height}");
                else
                {
                    line($"        time: {Draw.Q(s.Spec.TimeText)}");
                    if (s.Spec.Type == "nist")
                        line($"        window_minutes: {s.Spec.WindowMinutes}");
                }
                line($"        used: {(s.Used ? "true" : "false")}");
                if (s.Used)
                    line($"        value: {Draw.Q(s.Value)}");
                else
                    line($"        left_out: {Draw.Q(s.LeftOutReason)}");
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
            const string h = "          ", i = h + "  ";
            line("        nist:");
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
                    line($"{i}- reason: {Draw.Q(reason)}");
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
                    line($"{i}- id: {Draw.Q(id)}");
                    line($"{i}  pem: |");
                    foreach (var pemLine in certificate.ExportCertificatePem().Split('\n'))
                        line($"{i}    {pemLine.TrimEnd('\r')}");
                }
            }
        }

        // Every field of a pulse, exactly as NIST published it.
        static void WritePulse(Action<string> line, string i, NistPulse p)
        {
            line($"{i}uri: {Draw.Q(p.Uri)}");
            line($"{i}version: {Draw.Q(p.Version)}");
            line($"{i}cipher_suite: {p.CipherSuite}");
            line($"{i}period: {p.Period}");
            line($"{i}certificate_id: {Draw.Q(p.CertificateId)}");
            line($"{i}chain_index: {p.ChainIndex}");
            line($"{i}pulse_index: {p.PulseIndex}");
            line($"{i}time_stamp: {Draw.Q(p.TimeStampText)}");
            line($"{i}local_random_value: {Draw.Q(p.LocalRandomValue)}");
            line($"{i}external:");
            line($"{i}  source_id: {Draw.Q(p.ExternalSourceId)}");
            line($"{i}  status_code: {p.ExternalStatusCode}");
            line($"{i}  value: {Draw.Q(p.ExternalValue)}");
            line($"{i}list_values:");
            foreach (var v in p.ListValues)
            {
                line($"{i}  - type: {Draw.Q(v.Type)}");
                line($"{i}    uri: {Draw.Q(v.Uri)}");
                line($"{i}    value: {Draw.Q(v.Value)}");
            }
            line($"{i}precommitment_value: {Draw.Q(p.PrecommitmentValue)}");
            line($"{i}status_code: {p.StatusCode}");
            line($"{i}signature_value: {Draw.Q(p.SignatureValue)}");
            line($"{i}output_value: {Draw.Q(p.OutputValue)}");
        }

        static void WriteBitcoin(Action<string> line, BitcoinBlockResult b)
        {
            line("        bitcoin:");
            line("          block:");
            line($"            height: {b.Block.Height}");
            line($"            hash: {Draw.Q(b.Block.Hash)}");
            line($"            time: {Draw.Q(Utc(b.Block.Time))}");
            line($"          blocks_on_top: {b.BlocksOnTop}");
            line("          providers:");
            foreach (var provider in b.Sources)
                line($"            - {Draw.Q(provider)}");
            line("          headers:");
            foreach (var h in b.Headers)
            {
                line($"            - height: {h.Height}");
                line($"              hash: {Draw.Q(h.Hash)}");
                line($"              header: {Draw.Q(Convert.ToHexStringLower(h.Raw))}");
            }
        }

        static void WriteDrand(Action<string> line, DrandRound d)
        {
            line("        drand:");
            line($"          chain_hash: {Draw.Q(VerifiableDraw.Sources.Drand.ChainHash)}");
            line($"          scheme: {Draw.Q(VerifiableDraw.Sources.Drand.Scheme)}");
            line($"          public_key: {Draw.Q(VerifiableDraw.Sources.Drand.PublicKey)}");
            line($"          genesis_time: {VerifiableDraw.Sources.Drand.GenesisTime}");
            line($"          period_seconds: {VerifiableDraw.Sources.Drand.Period}");
            line($"          round: {d.Round}");
            line($"          round_time: {Draw.Q(Utc(d.Time.ToUnixTimeSeconds()))}");
            line($"          signature: {Draw.Q(d.Signature)}");
            line($"          randomness: {Draw.Q(d.Randomness)}");
            line($"          relay: {Draw.Q(d.Relay)}");
        }

        static void WriteEthereum(Action<string> line, EthereumResult e)
        {
            line("        ethereum:");
            line("          providers:");
            foreach (var provider in e.Providers)
                line($"            - {Draw.Q(provider)}");
            foreach (var (name, header) in new[] { ("previous", e.Previous), ("block", e.Block), ("next", e.Next) })
            {
                line($"          {name}:");
                line($"            number: {header.Number}");
                line($"            hash: {Draw.Q(header.GivenHash)}");
                line($"            time: {Draw.Q(Utc(header.Timestamp))}");
                line("            header:");
                foreach (var (field, value) in header.Fields)
                    line($"              {field}: {Draw.Q(value)}");
            }
        }

        static string Utc(long seconds) =>
            DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
    }
}
