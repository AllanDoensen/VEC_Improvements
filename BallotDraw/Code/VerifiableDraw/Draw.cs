using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BallotDrawRandNumGen.WebApi;
using VerifiableDraw.Sources;

namespace VerifiableDraw
{
    // One candidate, as read from the input file.
    public record Candidate(string Name, string Party);

    // A Council group: the candidates who share a column above the line, in
    // the order the group lodged them. Name is the name printed above the
    // column, or null for a group without one.
    public record Group(string Name, List<Candidate> Candidates);

    // One seat and its candidates, in input order. A district has only
    // Candidates. A region has Groups, and its Candidates are the ungrouped
    // candidates (either may be empty, but not both).
    public record Seat(string House, string Name, List<Candidate> Candidates, List<Group> Groups = null)
    {
        public bool IsRegion => Groups != null;
        public int CandidateCount => Candidates.Count + (Groups?.Sum(g => g.Candidates.Count) ?? 0);
    }

    public static class Draw
    {
        // Changing anything about how the draw works must change this label,
        // so results made by different methods can never be confused.
        public const string Method = "VerifiableDraw v2";

        // The seed for one seat: SHA-256 of these four lines of UTF-8 text,
        // joined by "\n" (no newline at the end):
        //
        //   VerifiableDraw v2
        //   <shared seed, as lowercase hex>
        //   <house: Assembly or Council>
        //   <seat name, exactly as in the input file>
        //
        // Anyone can check it with a standard tool, for example:
        //   printf 'VerifiableDraw v2\n<seed>\nAssembly\nAlbert Park District' | sha256sum
        //
        // A region has two draws, each with its own seed: the order of the
        // groups, and the order of the ungrouped candidates. Their seeds have
        // a fifth line, "groups" or "ungrouped":
        //   printf 'VerifiableDraw v2\n<seed>\nCouncil\nEastern Victoria Region\ngroups' | sha256sum
        public const string GroupsPart = "groups";
        public const string UngroupedPart = "ungrouped";

        public static byte[] SeatSeed(string sharedSeedHex, string house, string seat, string part = null)
        {
            var lines = new List<string> { Method, sharedSeedHex, house, seat };
            if (part != null)
                lines.Add(part);
            return SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", lines)));
        }

        // Shuffles a list with the VEC's shuffle, from the given seed.
        static List<T> Shuffle<T>(List<T> items, byte[] seed)
        {
            int[] order = new BallotDrawHelper().GenerateRandomPositions(items.Count, seed);
            // order[k] is the number (1, 2, ...) of the input item that goes
            // at position k + 1.
            return order.Select(n => items[n - 1]).ToList();
        }

        // Draws the ballot order for a district. Returns its candidates in
        // ballot paper order: the first is at position 1.
        public static List<Candidate> BallotOrder(Seat seat, string sharedSeedHex)
        {
            if (seat.IsRegion)
                throw new ArgumentException("A region's draw is of its groups, then its ungrouped candidates.");
            return Shuffle(seat.Candidates, SeatSeed(sharedSeedHex, seat.House, seat.Name));
        }

        // Draws the order of a region's groups. The first gets column A.
        public static List<Group> GroupOrder(Seat seat, string sharedSeedHex) =>
            seat.Groups.Count == 0 ? new List<Group>()
                : Shuffle(seat.Groups, SeatSeed(sharedSeedHex, seat.House, seat.Name, GroupsPart));

        // Draws the order of a region's ungrouped candidates, which come
        // after all the groups.
        public static List<Candidate> UngroupedOrder(Seat seat, string sharedSeedHex) =>
            seat.Candidates.Count == 0 ? new List<Candidate>()
                : Shuffle(seat.Candidates, SeatSeed(sharedSeedHex, seat.House, seat.Name, UngroupedPart));

        // The letter for the group in column n (0 for the first): A to Z,
        // then AA, AB, ... as on ballot papers with more than 26 groups.
        public static string GroupLetter(int n) =>
            n < 26 ? ((char)('A' + n)).ToString() : GroupLetter(n / 26 - 1) + (char)('A' + n % 26);

        // Writes the output file. The same inputs always give exactly the
        // same bytes: UTF-8 without a byte order mark, "\n" line endings,
        // seats and fields in a fixed order, and every text value quoted.
        //
        // inputFileName and inputSha256 identify the input file; seats are
        // the seats read from it by InputCheck. sharedSeed, when the seed came
        // from the sources named in the input file, adds them and the
        // evidence for each value; its Combined must be sharedSeedHex.
        public static string WriteOutput(string inputFileName, string inputSha256, string sharedSeedHex,
                                         string version, List<Seat> seats, SharedSeed sharedSeed = null)
        {
            var o = new StringBuilder();
            void Line(string s) => o.Append(s).Append('\n');

            Line("# Ballot draw result. Anyone can check it by running the same");
            Line("# program on the same input file with the same seed.");
            Line("draw:");
            Line($"  method: {Q(Method)}");
            Line($"  version: {Q(version)}");
            Line("  input:");
            Line($"    file: {Q(inputFileName)}");
            Line($"    sha256: {Q(inputSha256)}");
            Line("  seed:");
            if (sharedSeed == null)
                Line($"    combined: {Q(sharedSeedHex)}");
            else
                sharedSeed.WriteEvidence(Line);

            foreach (var (key, house) in new[] { ("assembly", "Assembly"), ("council", "Council") })
            {
                var inHouse = seats.Where(s => s.House == house).ToList();
                if (inHouse.Count == 0)
                    continue;
                Line($"{key}:");
                foreach (var seat in inHouse)
                {
                    Line($"  {Q(seat.Name)}:");
                    if (seat.IsRegion)
                    {
                        WriteRegion(Line, seat, sharedSeedHex);
                        continue;
                    }
                    Line($"    seed: {Q(Convert.ToHexStringLower(SeatSeed(sharedSeedHex, house, seat.Name)))}");
                    Line("    ballot:");
                    WriteCandidates(Line, BallotOrder(seat, sharedSeedHex), "      ");
                }
            }
            return o.ToString();
        }

        // A region: the groups in column order, each with its letter and its
        // candidates in their lodged order, then the ungrouped candidates in
        // their drawn order. A part with nothing in it is left out.
        static void WriteRegion(Action<string> line, Seat seat, string sharedSeedHex)
        {
            if (seat.Groups.Count > 0)
            {
                line("    groups:");
                line($"      seed: {Q(Convert.ToHexStringLower(SeatSeed(sharedSeedHex, seat.House, seat.Name, GroupsPart)))}");
                line("      ballot:");
                var groups = GroupOrder(seat, sharedSeedHex);
                for (int i = 0; i < groups.Count; i++)
                {
                    line($"        - group: {Q(GroupLetter(i))}");
                    // As in the input, a group without a name has "name:" with nothing after it.
                    line(groups[i].Name != null ? $"          name: {Q(groups[i].Name)}" : "          name:");
                    line("          candidates:");
                    foreach (var c in groups[i].Candidates)
                    {
                        line($"            - name: {Q(c.Name)}");
                        if (!string.IsNullOrEmpty(c.Party))
                            line($"              party: {Q(c.Party)}");
                    }
                }
            }
            if (seat.Candidates.Count > 0)
            {
                line("    ungrouped:");
                line($"      seed: {Q(Convert.ToHexStringLower(SeatSeed(sharedSeedHex, seat.House, seat.Name, UngroupedPart)))}");
                line("      ballot:");
                WriteCandidates(line, UngroupedOrder(seat, sharedSeedHex), "        ");
            }
        }

        static void WriteCandidates(Action<string> line, List<Candidate> ballot, string indent)
        {
            for (int i = 0; i < ballot.Count; i++)
            {
                line($"{indent}- position: {i + 1}");
                line($"{indent}  name: {Q(ballot[i].Name)}");
                if (!string.IsNullOrEmpty(ballot[i].Party))
                    line($"{indent}  party: {Q(ballot[i].Party)}");
            }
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

        // A shared seed is 32 bytes, the size of a SHA-256 hash, as the seed sources give it.
        public const int SeedHexDigits = 64;

        // Checks a seed given as hex and returns it in lowercase.
        public static string NormaliseSeed(string hex)
        {
            hex = hex.Trim().ToLowerInvariant();
            if (hex.Length != SeedHexDigits || !hex.All(Uri.IsHexDigit))
                throw new ArgumentException(
                    $"The seed must be {SeedHexDigits} hexadecimal digits (32 bytes, the size of a SHA-256 hash).");
            return hex;
        }
    }
}
