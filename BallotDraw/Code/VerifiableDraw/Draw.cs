using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BallotDrawRandNumGen.WebApi;
using YamlDotNet.RepresentationModel;

namespace VerifiableDraw
{
    // One candidate, as read from the input file.
    public record Candidate(string Name, string Party);

    // One seat (a district or a region) and its candidates, in input order.
    public record Seat(string House, string Name, List<Candidate> Candidates);

    public static class Draw
    {
        // Changing anything about how the draw works must change this label,
        // so results made by different methods can never be confused.
        public const string Method = "VerifiableDraw v1";

        // The seed for one seat: SHA-256 of these four lines of UTF-8 text,
        // joined by "\n" (no newline at the end):
        //
        //   VerifiableDraw v1
        //   <shared seed, as lowercase hex>
        //   <house: Assembly or Council>
        //   <seat name, exactly as in the input file>
        //
        // Anyone can check it with a standard tool, for example:
        //   printf 'VerifiableDraw v1\n<seed>\nAssembly\nAlbert Park District' | sha256sum
        public static byte[] SeatSeed(string sharedSeedHex, string house, string seat)
        {
            string text = string.Join("\n", Method, sharedSeedHex, house, seat);
            return SHA256.HashData(Encoding.UTF8.GetBytes(text));
        }

        // Draws the ballot order for one seat. Returns the seat's candidates
        // in ballot paper order: the first is at position 1.
        public static List<Candidate> BallotOrder(Seat seat, string sharedSeedHex)
        {
            byte[] seed = SeatSeed(sharedSeedHex, seat.House, seat.Name);
            int[] order = new BallotDrawHelper().GenerateRandomPositions(seat.Candidates.Count, seed);
            // order[k] is the number (1, 2, ...) of the input candidate who
            // goes at ballot position k + 1.
            return order.Select(n => seat.Candidates[n - 1]).ToList();
        }

        // Reads an input file in the format described in Data/Candidates.
        // Seats and candidates are kept in the order the file lists them.
        public static List<Seat> ReadInput(string path)
        {
            var yaml = new YamlStream();
            using (var reader = new StreamReader(path, new UTF8Encoding(false)))
                yaml.Load(reader);
            var root = (YamlMappingNode)yaml.Documents[0].RootNode;

            var seats = new List<Seat>();
            foreach (var (key, house) in new[] { ("assembly", "Assembly"), ("council", "Council") })
            {
                if (!root.Children.TryGetValue(new YamlScalarNode(key), out var houseNode))
                    continue;
                foreach (var entry in ((YamlMappingNode)houseNode).Children)
                {
                    string seatName = ((YamlScalarNode)entry.Key).Value;
                    var list = (YamlSequenceNode)((YamlMappingNode)entry.Value)
                        .Children[new YamlScalarNode("candidates")];
                    var candidates = new List<Candidate>();
                    foreach (YamlMappingNode c in list)
                    {
                        string name = ((YamlScalarNode)c.Children[new YamlScalarNode("name")]).Value;
                        string party = c.Children.TryGetValue(new YamlScalarNode("party"), out var p)
                            ? ((YamlScalarNode)p).Value : null;
                        candidates.Add(new Candidate(name, party));
                    }
                    if (candidates.Count == 0)
                        throw new InvalidDataException($"{seatName} has no candidates");
                    seats.Add(new Seat(house, seatName, candidates));
                }
            }
            return seats;
        }

        // Writes the output file. The same inputs always give exactly the
        // same bytes: UTF-8 without a byte order mark, "\n" line endings,
        // seats and fields in a fixed order, and every text value quoted.
        public static string WriteOutput(string inputPath, string sharedSeedHex,
                                         string version, List<Seat> seats)
        {
            byte[] input = File.ReadAllBytes(inputPath);
            var o = new StringBuilder();
            void Line(string s) => o.Append(s).Append('\n');

            Line("# Ballot draw result. Anyone can check it by running the same");
            Line("# program on the same input file with the same seed.");
            Line("draw:");
            Line($"  method: {Q(Method)}");
            Line($"  version: {Q(version)}");
            Line("  input:");
            Line($"    file: {Q(Path.GetFileName(inputPath))}");
            Line($"    sha256: {Q(Convert.ToHexStringLower(SHA256.HashData(input)))}");
            Line("  seed:");
            Line($"    combined: {Q(sharedSeedHex)}");

            foreach (var (key, house) in new[] { ("assembly", "Assembly"), ("council", "Council") })
            {
                var inHouse = seats.Where(s => s.House == house).ToList();
                if (inHouse.Count == 0)
                    continue;
                Line($"{key}:");
                foreach (var seat in inHouse)
                {
                    Line($"  {Q(seat.Name)}:");
                    Line($"    seed: {Q(Convert.ToHexStringLower(SeatSeed(sharedSeedHex, house, seat.Name)))}");
                    Line("    ballot:");
                    var ballot = BallotOrder(seat, sharedSeedHex);
                    for (int i = 0; i < ballot.Count; i++)
                    {
                        Line($"      - position: {i + 1}");
                        Line($"        name: {Q(ballot[i].Name)}");
                        if (!string.IsNullOrEmpty(ballot[i].Party))
                            Line($"        party: {Q(ballot[i].Party)}");
                    }
                }
            }
            return o.ToString();
        }

        // A double-quoted YAML string. Only \ and " are escaped, plus any
        // control characters as \uXXXX. Everything else is written as is.
        public static string Q(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char ch in s)
            {
                if (ch == '\\' || ch == '"') b.Append('\\').Append(ch);
                else if (ch < 0x20 || ch == 0x7f) b.Append($"\\u{(int)ch:x4}");
                else b.Append(ch);
            }
            return b.Append('"').ToString();
        }

        // Checks a seed given as hex and returns it in lowercase.
        public static string NormaliseSeed(string hex)
        {
            hex = hex.Trim().ToLowerInvariant();
            if (hex.Length == 0 || hex.Length % 2 != 0 || !hex.All(Uri.IsHexDigit))
                throw new ArgumentException("The seed must be hexadecimal, with an even number of digits.");
            return hex;
        }
    }
}
