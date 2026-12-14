using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
            "      any input file but the published one. Without OUTPUT.yaml, prints the result.";

        // The program's version, including the git commit it was built from.
        public static string Version { get; } = typeof(Draw).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

        // Runs a command. Returns the exit code: 0 for success, 1 for any problem.
        public static int Run(string[] args, TextWriter output, TextWriter errors, string version = null)
        {
            switch (args.FirstOrDefault())
            {
                case "check": return Check(args.Skip(1).ToList(), output);
                case "draw": return DrawCommand(args.Skip(1).ToList(), output, errors, version ?? Version);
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
