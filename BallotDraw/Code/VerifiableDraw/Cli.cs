using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using VerifiableDraw.Sources;

namespace VerifiableDraw
{
    // The command line. Kept apart from Program.cs so the tests can run it.
    public static class Cli
    {
        public const string Usage =
            "Usage:\n" +
            "  VerifiableDraw check REQUEST.yaml\n" +
            "      Checks a draw request and lists what it sets out: the draws, their entries and\n" +
            "      the seed sources, with the exact time of each. Reports every problem, with its line.\n" +
            "  VerifiableDraw publish REQUEST.yaml [PUBLISHED.draw.yaml]\n" +
            "      Checks the draw request, then writes the published draw file and its fingerprint\n" +
            "      file (PUBLISHED.draw.yaml.sha256). Without a name, the published draw file is named\n" +
            "      after the request: nepean-2026.yaml or nepean-2026.request.yaml give\n" +
            "      nepean-2026.draw.yaml. Never replaces a file that exists.\n" +
            "  VerifiableDraw draw PUBLISHED.draw.yaml [RESULT.result.yaml] [--fingerprint HEX]\n" +
            "                     [--manual NUMBERS]\n" +
            "      Checks the published draw file, gets and checks each seed source's value, and draws\n" +
            "      every draw. Writes the draw result, with the evidence for each value, and its\n" +
            "      fingerprint file. Without a name, nepean-2026.draw.yaml gives\n" +
            "      nepean-2026.result.yaml. With --fingerprint, refuses any published draw file but the\n" +
            "      one with that fingerprint. If it names a public manual draw, give the numbers drawn\n" +
            "      with --manual, separated by commas, e.g. --manual \"7, 23, 31\". Never replaces a\n" +
            "      file that exists.\n" +
            "  VerifiableDraw verify PUBLISHED.draw.yaml RESULT.result.yaml [--fingerprint HEX]\n" +
            "      Checks a draw result without the seed sources' websites: the published draw file,\n" +
            "      the evidence for each seed value, the seed and every draw. The draw result must be\n" +
            "      exactly what this program writes. Lists anything the evidence can't show.\n" +
            "  VerifiableDraw seed nist TIME\n" +
            "      Gets and checks the NIST Randomness Beacon pulse for TIME: the first pulse at or\n" +
            "      after it. TIME is ISO 8601 with a time zone, e.g. 2026-11-09T14:00:00+11:00.\n" +
            "  VerifiableDraw seed drand TIME\n" +
            "      Gets and checks the drand (League of Entropy, quicknet) round for TIME.\n" +
            "  VerifiableDraw seed ethereum TIME\n" +
            "      Gets and checks Ethereum's RANDAO value just after the first block at or after TIME,\n" +
            "      once finalized. Checked against two providers.\n" +
            "  VerifiableDraw seed bitcoin HEIGHT\n" +
            "      Gets and checks the hash of Bitcoin block HEIGHT, once 2 blocks are on top of it.\n" +
            "      Checked against two providers.";

        // The program's version, including the git commit it was built from.
        public static string Version { get; } = typeof(Draw).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

        // Runs a command. Returns the exit code: 0 for success, 1 for any problem.
        // version is written into the files made; tests give their own.
        // http is for the seed sources; tests give their own.
        // clock gives the current time; tests give their own.
        public static int Run(string[] args, TextWriter output, TextWriter errors, string version = null,
                              HttpClient http = null, Func<DateTimeOffset> clock = null)
        {
            clock ??= () => DateTimeOffset.UtcNow;
            var rest = args.Skip(1).ToList();
            switch (args.FirstOrDefault())
            {
                case "check": return CheckCommand(rest, output, errors, clock(), http);
                case "publish": return PublishCommand(rest, output, errors, version ?? Version, clock(), http);
                case "draw": return DrawCommand(rest, output, errors, version ?? Version, http, clock());
                case "verify": return VerifyCommand(rest, output, errors);
                case "seed": return SeedCommand(rest, output, errors, http, clock());
                default:
                    errors.WriteLine(Usage);
                    return 1;
            }
        }

        // ---------------------------------------------------- check, publish

        static int CheckCommand(List<string> args, TextWriter output, TextWriter errors, DateTimeOffset now, HttpClient http)
        {
            if (args.Count != 1 || args[0].StartsWith("--", StringComparison.Ordinal))
            {
                errors.WriteLine(Usage);
                return 1;
            }
            var request = ReadRequest(args[0], output, errors, now, http);
            if (request == null)
                return 1;
            output.WriteLine("Ready to publish.");
            return 0;
        }

        static int PublishCommand(List<string> args, TextWriter output, TextWriter errors, string version,
                                  DateTimeOffset now, HttpClient http)
        {
            if (args.Count < 1 || args.Count > 2 || args.Any(a => a.StartsWith("--", StringComparison.Ordinal)))
            {
                errors.WriteLine(Usage);
                return 1;
            }
            string target = args.Count == 2 ? args[1] : NameAfter(args[0], ".request.yaml", ".draw.yaml");
            var request = ReadRequest(args[0], output, errors, now, http);
            if (request == null)
                return 1;
            string text = PublishedDrawFile.Write(request.Plan, version);
            if (!WriteWithFingerprint(target, text, output, errors, out string fingerprint))
                return 1;
            output.WriteLine($"Fingerprint: {fingerprint}");
            output.WriteLine("Publish both files before the first seed time.");
            return 0;
        }

        // Reads and checks a draw request, and reports what it sets out, or
        // its problems. Returns null if it can't be used.
        static DrawRequest ReadRequest(string path, TextWriter output, TextWriter errors, DateTimeOffset now, HttpClient http)
        {
            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                errors.WriteLine($"Can't read the draw request {path}: {e.Message}");
                return null;
            }
            var request = DrawRequest.Read(bytes);
            if (!request.Ok)
            {
                foreach (var problem in request.Problems)
                    output.WriteLine($"{path}:{problem}");
                output.WriteLine($"Not ready: {Count(request.Problems.Count, "error")}. Fix them, then check again.");
                return null;
            }
            var plan = request.Plan;
            output.WriteLine($"Election: {plan.Election}");
            output.WriteLine($"Prepared from: {plan.PreparedFrom}");
            int? bitcoinHeight = null;
            foreach (var s in plan.Sources)
            {
                if (s.Type == "bitcoin")
                {
                    output.WriteLine($"Seed: {s.Name}, once {BitcoinBlock.DefaultBlocksOnTop} blocks are on top of it");
                    // Warn if the block is already mined. This needs the
                    // internet; without it, the warning is just left out.
                    bitcoinHeight ??= CurrentBitcoinHeight(http);
                    if (bitcoinHeight >= s.Height)
                        output.WriteLine($"  Warning: block {s.Height} has already been mined (the newest block is "
                            + $"{bitcoinHeight}), so its hash may already be public.");
                    continue;
                }
                string melbourne = s.Time.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
                output.WriteLine($"Seed: {s.Name} (Melbourne time {melbourne})"
                    + (s.Type == "nist" ? $", window {Count(s.WindowMinutes, "minute")}" : "")
                    + (s.Type == "manual" ? $": {s.Form}" : ""));
                // The timing of a manual draw is for the VEC to manage.
                if (s.Type != "manual" && s.Time <= now)
                    output.WriteLine("  Warning: this time has already passed, so this value may already be public.");
            }
            output.WriteLine($"Draws: {Count(plan.Draws.Count, "draw")}, {Count(plan.EntryCount, "entry", "entries")}");
            foreach (var d in plan.Draws)
                output.WriteLine($"  {d.Name}: {Count(d.Entries.Count, "entry", "entries")}{(d.Note != null ? ", with a note" : "")}");
            return request;
        }

        // ------------------------------------------------------------ draw

        // Removes "--name VALUE" from args. Returns false (after reporting it)
        // if the value is missing.
        static bool TakeOption(List<string> args, string name, string what, TextWriter errors, out string value)
        {
            value = null;
            int option = args.IndexOf(name);
            if (option < 0)
                return true;
            if (option + 1 >= args.Count)
            {
                errors.WriteLine($"{name} needs {what} after it.");
                return false;
            }
            value = args[option + 1];
            args.RemoveRange(option, 2);
            return true;
        }

        // Checks a --fingerprint value, if given, and makes it lowercase.
        static bool TidyFingerprint(ref string fingerprint, TextWriter errors)
        {
            if (fingerprint == null)
                return true;
            fingerprint = fingerprint.Trim().ToLowerInvariant();
            if (fingerprint.Length == 64 && fingerprint.All(Uri.IsHexDigit))
                return true;
            errors.WriteLine("--fingerprint must be 64 hexadecimal digits.");
            return false;
        }

        static int DrawCommand(List<string> args, TextWriter output, TextWriter errors, string version,
                               HttpClient http, DateTimeOffset now)
        {
            if (!TakeOption(args, "--fingerprint", "the published fingerprint", errors, out string expected)
                || !TidyFingerprint(ref expected, errors)
                || !TakeOption(args, "--manual", "the numbers drawn, separated by commas", errors, out string manual))
                return 1;
            if (args.Count < 1 || args.Count > 2 || args.Any(a => a.StartsWith("--", StringComparison.Ordinal)))
            {
                errors.WriteLine(Usage);
                return 1;
            }
            string path = args[0];
            string target = args.Count == 2 ? args[1] : NameAfter(path, ".draw.yaml", ".result.yaml");

            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                errors.WriteLine($"Can't read the published draw file {path}: {e.Message}");
                return 1;
            }
            PublishedDraw published;
            try
            {
                published = PublishedDrawFile.Read(bytes);
            }
            catch (FileProblemException e)
            {
                errors.WriteLine($"Can't draw: {e.Message}");
                return 1;
            }
            if (expected != null && expected != published.Fingerprint)
            {
                errors.WriteLine($"Can't draw: the published draw file's fingerprint is {published.Fingerprint}, "
                    + $"but {expected} was expected. This isn't the published file.");
                return 1;
            }
            if (manual != null && !published.Plan.Sources.Any(s => s.Type == "manual"))
            {
                errors.WriteLine("Can't draw: --manual is given, but the published draw file names no manual draw.");
                return 1;
            }
            output.WriteLine($"Published draw file: {path}, fingerprint {published.Fingerprint}");

            SharedSeed seed;
            bool ownClient = http == null;
            http ??= NewHttpClient();
            try
            {
                seed = SharedSeed.GetAsync(published.Plan.Sources, new NistBeacon(http), new BitcoinBlock(http), now,
                        new Drand(http), new Ethereum(http), manual)
                    .GetAwaiter().GetResult();
            }
            catch (SeedSourceException e)
            {
                errors.WriteLine($"Can't draw yet: {e.Message}");
                return 1;
            }
            finally
            {
                if (ownClient)
                    http.Dispose();
            }
            foreach (var s in seed.Sources)
                output.WriteLine($"Seed: {s.Spec.Name}: " + (s.Used ? $"used, {s.Value}" : $"left out. {s.LeftOutReason}"));
            output.WriteLine($"Seed: combined, {seed.Combined}");

            string result = Draw.WriteResult(Path.GetFileName(path), published.Fingerprint, published.Plan, version, seed);
            if (!WriteWithFingerprint(target, result, output, errors, out string fingerprint))
                return 1;
            output.WriteLine($"Fingerprint: {fingerprint}");
            output.WriteLine($"Drew {Count(published.Plan.Draws.Count, "draw")}. Publish both files.");
            return 0;
        }

        // ---------------------------------------------------------- verify

        static int VerifyCommand(List<string> args, TextWriter output, TextWriter errors)
        {
            if (!TakeOption(args, "--fingerprint", "the published fingerprint", errors, out string expected)
                || !TidyFingerprint(ref expected, errors))
                return 1;
            if (args.Count != 2 || args.Any(a => a.StartsWith("--", StringComparison.Ordinal)))
            {
                errors.WriteLine(Usage);
                return 1;
            }
            byte[] published, result;
            try
            {
                published = File.ReadAllBytes(args[0]);
                result = File.ReadAllBytes(args[1]);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                errors.WriteLine($"Can't read the file: {e.Message}");
                return 1;
            }

            var report = Verify.Run(published, result);
            foreach (var line in report.Checked)
                output.WriteLine(line);
            if (report.Verified && expected != null)
            {
                if (expected == Draw.Sha256Hex(published))
                    output.WriteLine("Published draw file: its fingerprint is the one given with --fingerprint.");
                else
                    report.Failure = $"The published draw file's fingerprint isn't {expected}, the one given with "
                        + "--fingerprint. This isn't the published draw file.";
            }
            if (!report.Verified)
            {
                output.WriteLine($"NOT VERIFIED: {report.Failure}");
                return 1;
            }
            foreach (var line in report.NotChecked)
                output.WriteLine($"Not shown by the draw result: {line}");
            if (report.ResultVersion != Version)
                output.WriteLine($"Note: the draw result was made by version {report.ResultVersion}; this is version {Version}.");
            output.WriteLine("Verified.");
            return 0;
        }

        // ----------------------------------------------------------- files

        // The name of a file made from another: in the same folder, with the
        // other's ending (or .yaml) replaced. nepean-2026.request.yaml and
        // nepean-2026.yaml both give nepean-2026.draw.yaml.
        public static string NameAfter(string path, string fromEnding, string toEnding)
        {
            string name = Path.GetFileName(path);
            foreach (var ending in new[] { fromEnding, ".yaml", ".yml" })
                if (name.EndsWith(ending, StringComparison.OrdinalIgnoreCase) && name.Length > ending.Length)
                {
                    name = name[..^ending.Length];
                    break;
                }
            return Path.Combine(Path.GetDirectoryName(path) ?? "", name + toEnding);
        }

        // Writes a file the program made, and its fingerprint file beside it.
        // Never replaces a file that exists: a published file must not be
        // overwritten by mistake.
        static bool WriteWithFingerprint(string path, string text, TextWriter output, TextWriter errors, out string fingerprint)
        {
            byte[] bytes = new UTF8Encoding(false).GetBytes(text);
            fingerprint = Draw.Sha256Hex(bytes);
            string fingerprintPath = path + ".sha256";
            foreach (var p in new[] { path, fingerprintPath })
                if (File.Exists(p))
                {
                    errors.WriteLine($"Can't write {p}: it already exists. Delete it first, or give another name.");
                    return false;
                }
            try
            {
                File.WriteAllBytes(path, bytes);
                File.WriteAllText(fingerprintPath, Draw.FingerprintFile(fingerprint, Path.GetFileName(path)), new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                errors.WriteLine($"Can't write {path}: {e.Message}");
                return false;
            }
            output.WriteLine($"Wrote {path} and its fingerprint file {fingerprintPath}.");
            return true;
        }

        // ------------------------------------------------------------ seed

        // The newest Bitcoin block's height, or null if it can't be found.
        static int? CurrentBitcoinHeight(HttpClient http)
        {
            bool ownClient = http == null;
            http ??= NewHttpClient(TimeSpan.FromSeconds(10));
            try
            {
                return new BitcoinBlock(http).CurrentHeightAsync().GetAwaiter().GetResult();
            }
            catch (SeedSourceException)
            {
                return null;
            }
            finally
            {
                if (ownClient)
                    http.Dispose();
            }
        }

        static int SeedCommand(List<string> args, TextWriter output, TextWriter errors, HttpClient http, DateTimeOffset now)
        {
            if (args.Count != 2 || !SeedSourceSpec.Types.Contains(args[0]))
            {
                errors.WriteLine(Usage);
                return 1;
            }
            int height = 0;
            DateTimeOffset time = default;
            if (args[0] == "bitcoin")
            {
                if (!int.TryParse(args[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out height)
                    || height < 1)
                {
                    errors.WriteLine($"\"{args[1]}\" isn't a block height. Give the block's number, for example 980200.");
                    return 1;
                }
            }
            else if (!TryParseTime(args[1], out time))
            {
                errors.WriteLine($"\"{args[1]}\" isn't a time with a time zone. Use ISO 8601, for example "
                    + "2026-11-09T14:00:00+11:00 or 2026-11-09T03:00:00Z.");
                return 1;
            }

            bool ownClient = http == null;
            http ??= NewHttpClient();
            try
            {
                if (args[0] == "bitcoin")
                    return SeedBitcoin(http, height, output);
                if (args[0] == "drand")
                {
                    var d = new Drand(http).GetRoundAtOrAfterAsync(time, now).GetAwaiter().GetResult();
                    output.WriteLine($"drand (quicknet): the first round at or after {time.UtcDateTime:yyyy-MM-dd'T'HH:mm:ss'Z'}");
                    output.WriteLine($"  Round:   {d.Round}, at {d.Time.UtcDateTime:yyyy-MM-dd'T'HH:mm:ss'Z'}");
                    output.WriteLine($"  Relay:   {d.Relay}");
                    output.WriteLine($"  Checked: the League of Entropy's signature on the round, and randomness = SHA-256(signature)");
                    output.WriteLine($"Value: {d.Randomness}");
                    return 0;
                }
                if (args[0] == "ethereum")
                {
                    var e = new Ethereum(http).GetAtOrAfterAsync(time).GetAwaiter().GetResult();
                    static string U(long s) => DateTimeOffset.FromUnixTimeSeconds(s).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
                    output.WriteLine($"Ethereum: the RANDAO value after the first block at or after {time.UtcDateTime:yyyy-MM-dd'T'HH:mm:ss'Z'}");
                    output.WriteLine($"  Block:   {e.Block.Number}, at {U(e.Block.Timestamp)} (the block before: {U(e.Previous.Timestamp)})");
                    output.WriteLine($"  Value from block {e.Next.Number} (its prevRandao), finalized");
                    output.WriteLine($"  Checked: 3 headers' hashes and links, finalized, same blocks from {string.Join(" and ", e.Providers)}");
                    output.WriteLine($"Value: {e.Value}");
                    return 0;
                }
                var result = new NistBeacon(http).GetPulseAtOrAfterAsync(time).GetAwaiter().GetResult();
                var pulse = result.Pulse;
                output.WriteLine($"NIST Randomness Beacon: the first pulse at or after {time.UtcDateTime:yyyy-MM-dd'T'HH:mm:ss'Z'}");
                output.WriteLine($"  Pulse:      {pulse.Uri}");
                output.WriteLine($"  Time stamp: {pulse.TimeStampText}");
                output.WriteLine($"  Previous:   {result.Previous.Uri} ({result.Previous.TimeStampText})");
                output.WriteLine($"  Checked:    first at or after the time, output value, link to the previous pulse,");
                output.WriteLine($"              certificate ({result.Certificate.GetNameInfo(System.Security.Cryptography.X509Certificates.X509NameType.SimpleName, false)}, trusted), NIST's signature");
                foreach (var note in result.Notes)
                    output.WriteLine($"  Note:       {note}");
                output.WriteLine($"Value: {result.Value}");
                return 0;
            }
            catch (SeedSourceException e)
            {
                errors.WriteLine(e.Message);
                return 1;
            }
            finally
            {
                if (ownClient)
                    http.Dispose();
            }
        }

        static int SeedBitcoin(HttpClient http, int height, TextWriter output)
        {
            var result = new BitcoinBlock(http).GetBlockAtHeightAsync(height).GetAwaiter().GetResult();
            output.WriteLine($"Bitcoin: block {result.Height}");
            output.WriteLine($"  Block time: {DateTimeOffset.FromUnixTimeSeconds(result.Block.Time).UtcDateTime:yyyy-MM-dd'T'HH:mm:ss'Z'} (set by the miner)");
            output.WriteLine($"  Checked:    {result.Headers.Count} headers' hashes, links and proof of work, {result.BlocksOnTop} blocks on top,");
            output.WriteLine($"              same blocks from {string.Join(" and ", result.Sources)}");
            output.WriteLine($"Value: {result.Value}");
            return 0;
        }

        public static bool TryParseTime(string text, out DateTimeOffset time) =>
            SeedSourceSpec.TryParseTime(text, out time);

        static HttpClient NewHttpClient(TimeSpan? timeout = null)
        {
            var http = new HttpClient { Timeout = timeout ?? TimeSpan.FromSeconds(30) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("VerifiableDraw/" + Version.Split('+')[0]);
            return http;
        }

        static string Count(int n, string thing, string things = null) =>
            $"{n:N0} {(n == 1 ? thing : things ?? thing + "s")}";
    }
}
