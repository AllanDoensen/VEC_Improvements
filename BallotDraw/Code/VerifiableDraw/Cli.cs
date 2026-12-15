using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using VerifiableDraw.Sources;
using System.Reflection;
using System.Text;

namespace VerifiableDraw
{
    // The command line. Kept apart from Program.cs so the tests can run it.
    public static class Cli
    {
        public const string Usage =
            "Usage:\n" +
            "  VerifiableDraw check INPUT.yaml\n" +
            "      Checks an input file before the seed is known, and prints its SHA-256 to publish.\n" +
            "  VerifiableDraw draw INPUT.yaml [OUTPUT.yaml] [--seed HEX] [--input-sha256 HEX]\n" +
            "      Checks the input file again, gets and checks the seed from the sources the file\n" +
            "      names, and draws every seat. The output file records the evidence for each value.\n" +
            "      --seed gives the seed directly instead (for tests and re-runs). With --input-sha256,\n" +
            "      refuses any input file but the published one. Without OUTPUT.yaml, prints the result.\n" +
            "  VerifiableDraw verify INPUT.yaml OUTPUT.yaml [--input-sha256 HEX]\n" +
            "      Checks a published result without the seed sources' websites: the input file, the\n" +
            "      evidence for each seed value, the shared seed and every ballot. The output file must\n" +
            "      be exactly what this program writes. Lists anything the evidence can't show.\n" +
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
        // http is for the seed commands; tests give their own.
        // clock gives the current time; tests give their own.
        public static int Run(string[] args, TextWriter output, TextWriter errors, string version = null,
                              HttpClient http = null, Func<DateTimeOffset> clock = null)
        {
            clock ??= () => DateTimeOffset.UtcNow;
            switch (args.FirstOrDefault())
            {
                case "check": return Check(args.Skip(1).ToList(), output, clock(), http);
                case "draw": return DrawCommand(args.Skip(1).ToList(), output, errors, version ?? Version, http, clock());
                case "seed": return SeedCommand(args.Skip(1).ToList(), output, errors, http, clock());
                case "verify": return VerifyCommand(args.Skip(1).ToList(), output, errors);
                default:
                    errors.WriteLine(Usage);
                    return 1;
            }
        }

        static int Check(List<string> args, TextWriter output, DateTimeOffset now, HttpClient http)
        {
            if (args.Count != 1 || args[0].StartsWith("--", StringComparison.Ordinal))
            {
                output.WriteLine(Usage);
                return 1;
            }
            string path = args[0];
            if (!TryRead(path, output, out var check))
                return 1;

            foreach (var problem in check.Problems)
                output.WriteLine($"{path}:{problem}");
            int errorCount = check.Errors.Count();
            if (errorCount > 0)
            {
                output.WriteLine($"Not ready to draw: {Count(errorCount, "error")}.");
                return 1;
            }
            foreach (var (house, kind) in new[] { ("Assembly", "district"), ("Council", "region") })
            {
                var seats = check.Seats.Where(s => s.House == house).ToList();
                if (seats.Count > 0)
                    output.WriteLine($"{house}: {Count(seats.Count, kind)}, {Count(seats.Sum(s => s.CandidateCount), "candidate")}");
            }
            if (check.SeedSources == null)
                output.WriteLine("Seed: the file names no seed sources, so the seed must be given with --seed.");
            int? bitcoinHeight = null;
            foreach (var s in check.SeedSources ?? new List<SeedSourceSpec>())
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
                }
                else
                {
                    output.WriteLine(s.Type == "nist" ? $"Seed: {s.Name}, window {Count(s.WindowMinutes, "minute")}" : $"Seed: {s.Name}");
                    if (s.Time <= now)
                        output.WriteLine($"  Warning: this time has already passed, so this value may already be public.");
                }
            }
            output.WriteLine($"SHA-256: {check.Sha256}");
            output.WriteLine("Ready to draw. Publish this file and its SHA-256 before the seed is known.");
            return 0;
        }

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

        static int DrawCommand(List<string> args, TextWriter output, TextWriter errors, string version,
                               HttpClient http, DateTimeOffset now)
        {
            if (!TakeOption(args, "--input-sha256", "the published SHA-256", errors, out string expectedSha256)
                || !TakeOption(args, "--seed", "the seed in hexadecimal", errors, out string seedOption)
                || !TidySha256(ref expectedSha256, errors))
                return 1;
            if (args.Count < 1 || args.Count > 2 || args.Any(a => a.StartsWith("--", StringComparison.Ordinal)))
            {
                errors.WriteLine(Usage);
                return 1;
            }
            string path = args[0];
            string outputPath = args.Count == 2 ? args[1] : null;

            string seed = null;
            if (seedOption != null)
            {
                try
                {
                    seed = Draw.NormaliseSeed(seedOption);
                }
                catch (ArgumentException e)
                {
                    errors.WriteLine(e.Message);
                    return 1;
                }
            }

            if (!TryRead(path, errors, out var check))
                return 1;
            foreach (var problem in check.Problems)
                errors.WriteLine($"{path}:{problem}");
            if (!check.Ok)
            {
                errors.WriteLine($"Can't draw: the input file has {Count(check.Errors.Count(), "error")}.");
                return 1;
            }
            if (expectedSha256 != null && expectedSha256 != check.Sha256)
            {
                errors.WriteLine($"Can't draw: the input file's SHA-256 is {check.Sha256}, "
                    + $"but {expectedSha256} was expected. This isn't the published file.");
                return 1;
            }

            SharedSeed sharedSeed = null;
            if (seed != null)
            {
                if (check.SeedSources != null)
                    errors.WriteLine("Note: the seed was given with --seed, so the seed sources in the input file weren't used.");
            }
            else if (check.SeedSources == null)
            {
                errors.WriteLine("Can't draw: the input file names no seed sources (a seed section), "
                    + "so give the seed with --seed HEX.");
                return 1;
            }
            else
            {
                bool ownClient = http == null;
                http ??= NewHttpClient();
                try
                {
                    sharedSeed = SharedSeed.GetAsync(check.SeedSources, new NistBeacon(http), new BitcoinBlock(http), now,
                            new Drand(http), new Ethereum(http))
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
                foreach (var s in sharedSeed.Sources)
                    errors.WriteLine($"Seed: {s.Spec.Name}: "
                        + (s.Used ? $"used, {s.Value}" : $"left out. {s.LeftOutReason}"));
                errors.WriteLine($"Seed: combined, {sharedSeed.Combined}");
                seed = sharedSeed.Combined;
            }

            string result = Draw.WriteOutput(Path.GetFileName(path), check.Sha256, seed, version, check.Seats, sharedSeed);
            if (outputPath != null)
            {
                try
                {
                    File.WriteAllText(outputPath, result, new UTF8Encoding(false));
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    errors.WriteLine($"Can't write the output file {outputPath}: {e.Message}");
                    return 1;
                }
            }
            else
            {
                output.Write(result);
            }
            return 0;
        }

        // Checks a --input-sha256 value, if given, and makes it lowercase.
        static bool TidySha256(ref string sha256, TextWriter errors)
        {
            if (sha256 == null)
                return true;
            sha256 = sha256.Trim().ToLowerInvariant();
            if (sha256.Length == 64 && sha256.All(Uri.IsHexDigit))
                return true;
            errors.WriteLine("--input-sha256 must be 64 hexadecimal digits.");
            return false;
        }

        static int VerifyCommand(List<string> args, TextWriter output, TextWriter errors)
        {
            if (!TakeOption(args, "--input-sha256", "the published SHA-256", errors, out string expectedSha256)
                || !TidySha256(ref expectedSha256, errors))
                return 1;
            if (args.Count != 2 || args.Any(a => a.StartsWith("--", StringComparison.Ordinal)))
            {
                errors.WriteLine(Usage);
                return 1;
            }
            byte[] input, result;
            try
            {
                input = File.ReadAllBytes(args[0]);
                result = File.ReadAllBytes(args[1]);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                errors.WriteLine($"Can't read the file: {e.Message}");
                return 1;
            }

            var report = Verify.Run(input, result);
            foreach (var line in report.Checked)
                output.WriteLine(line);
            if (report.Verified && expectedSha256 != null)
            {
                if (expectedSha256 == Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(input)))
                    output.WriteLine("Input: its SHA-256 is the published one given with --input-sha256.");
                else
                    report.Failure = $"The input file's SHA-256 isn't {expectedSha256}, the one given with --input-sha256. "
                        + "This isn't the published input file.";
            }
            if (!report.Verified)
            {
                output.WriteLine($"NOT VERIFIED: {report.Failure}");
                return 1;
            }
            foreach (var line in report.NotChecked)
                output.WriteLine($"Not shown by the output file: {line}");
            if (report.OutputVersion != Version)
                output.WriteLine($"Note: the output was made by version {report.OutputVersion}; this is version {Version}.");
            output.WriteLine("Verified.");
            return 0;
        }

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

        // Reads the file's bytes once: the same bytes are checked, hashed and drawn.
        static bool TryRead(string path, TextWriter errors, out InputCheck check)
        {
            try
            {
                check = InputCheck.Run(File.ReadAllBytes(path));
                return true;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                errors.WriteLine($"Can't read the input file {path}: {e.Message}");
                check = null;
                return false;
            }
        }

        static string Count(int n, string thing) => $"{n:N0} {thing}{(n == 1 ? "" : "s")}";
    }
}
