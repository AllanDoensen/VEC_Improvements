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
            "  VerifiableDraw draw INPUT.yaml SEED [OUTPUT.yaml] [--input-sha256 HEX]\n" +
            "      Checks the input file again and draws every seat. With --input-sha256, refuses\n" +
            "      any input file but the published one. Without OUTPUT.yaml, prints the result.\n" +
            "  VerifiableDraw seed nist TIME\n" +
            "      Gets and checks the NIST Randomness Beacon pulse for TIME: the first pulse at or\n" +
            "      after it. TIME is ISO 8601 with a time zone, e.g. 2026-11-09T14:00:00+11:00.\n" +
            "  VerifiableDraw seed bitcoin TIME\n" +
            "      Gets and checks the Bitcoin block for TIME: the first block whose median time is at\n" +
            "      or after it, once 6 blocks are on top of it. Checked against two providers.";

        // The program's version, including the git commit it was built from.
        public static string Version { get; } = typeof(Draw).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

        // Runs a command. Returns the exit code: 0 for success, 1 for any problem.
        // http is for the seed commands; tests give their own.
        public static int Run(string[] args, TextWriter output, TextWriter errors, string version = null,
                              HttpClient http = null)
        {
            switch (args.FirstOrDefault())
            {
                case "check": return Check(args.Skip(1).ToList(), output);
                case "draw": return DrawCommand(args.Skip(1).ToList(), output, errors, version ?? Version);
                case "seed": return SeedCommand(args.Skip(1).ToList(), output, errors, http);
                default:
                    errors.WriteLine(Usage);
                    return 1;
            }
        }

        static int Check(List<string> args, TextWriter output)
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
                    output.WriteLine($"{house}: {Count(seats.Count, kind)}, {Count(seats.Sum(s => s.Candidates.Count), "candidate")}");
            }
            output.WriteLine($"SHA-256: {check.Sha256}");
            output.WriteLine("Ready to draw. Publish this file and its SHA-256 before the seed is known.");
            return 0;
        }

        static int DrawCommand(List<string> args, TextWriter output, TextWriter errors, string version)
        {
            string expectedSha256 = null;
            int option = args.IndexOf("--input-sha256");
            if (option >= 0)
            {
                if (option + 1 >= args.Count)
                {
                    errors.WriteLine("--input-sha256 needs the published SHA-256 after it.");
                    return 1;
                }
                expectedSha256 = args[option + 1].Trim().ToLowerInvariant();
                args.RemoveRange(option, 2);
                if (expectedSha256.Length != 64 || !expectedSha256.All(Uri.IsHexDigit))
                {
                    errors.WriteLine("--input-sha256 must be 64 hexadecimal digits.");
                    return 1;
                }
            }
            if (args.Count < 2 || args.Count > 3 || args.Any(a => a.StartsWith("--", StringComparison.Ordinal)))
            {
                errors.WriteLine(Usage);
                return 1;
            }
            string path = args[0];

            string seed;
            try
            {
                seed = Draw.NormaliseSeed(args[1]);
            }
            catch (ArgumentException e)
            {
                errors.WriteLine(e.Message);
                return 1;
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

            string result = Draw.WriteOutput(Path.GetFileName(path), check.Sha256, seed, version, check.Seats);
            if (args.Count == 3)
            {
                try
                {
                    File.WriteAllText(args[2], result, new UTF8Encoding(false));
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    errors.WriteLine($"Can't write the output file {args[2]}: {e.Message}");
                    return 1;
                }
            }
            else
            {
                output.Write(result);
            }
            return 0;
        }

        static int SeedCommand(List<string> args, TextWriter output, TextWriter errors, HttpClient http)
        {
            if (args.Count != 2 || (args[0] != "nist" && args[0] != "bitcoin"))
            {
                errors.WriteLine(Usage);
                return 1;
            }
            if (!TryParseTime(args[1], out var time))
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
                    return SeedBitcoin(http, time, output);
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

        static int SeedBitcoin(HttpClient http, DateTimeOffset time, TextWriter output)
        {
            var result = new BitcoinBlock(http).GetBlockAtOrAfterAsync(time).GetAwaiter().GetResult();
            static string Utc(long s) => DateTimeOffset.FromUnixTimeSeconds(s).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
            output.WriteLine($"Bitcoin: the first block whose median time is at or after {time.UtcDateTime:yyyy-MM-dd'T'HH:mm:ss'Z'}");
            output.WriteLine($"  Block:       {result.Block.Height}");
            output.WriteLine($"  Median time: {Utc(result.MedianTime)} (the block before: {Utc(result.PreviousMedianTime)})");
            output.WriteLine($"  Block time:  {Utc(result.Block.Time)} (set by the miner)");
            output.WriteLine($"  Checked:     first with a median time at or after the time, {result.Headers.Count} headers' hashes,");
            output.WriteLine($"               links and proof of work, {result.BlocksOnTop} blocks on top, same blocks from {string.Join(" and ", result.Sources)}");
            output.WriteLine($"Value: {result.Value}");
            return 0;
        }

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

        static HttpClient NewHttpClient()
        {
            var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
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
