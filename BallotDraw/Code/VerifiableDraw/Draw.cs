using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using BallotDrawRandNumGen.WebApi;
using VerifiableDraw.Sources;

namespace VerifiableDraw
{
    // One draw: its name, an optional note, and its entries, all tidied, with
    // the entries in TextRules order.
    public record PlannedDraw(string Name, string Note, List<string> Entries);

    // Everything a published draw file fixes: the election, where the
    // entries came from, the seed sources (in the fixed order nist, bitcoin,
    // drand, ethereum) and the draws (in TextRules order of their names).
    public record DrawPlan(string Election, string PreparedFrom, List<SeedSourceSpec> Sources, List<PlannedDraw> Draws)
    {
        // Puts the sources and draws, and each draw's entries, in their fixed
        // orders. Assumes no two draw names, and no two entries in a draw,
        // have the same sort key (DrawRequest and PublishedDrawFile check).
        public static DrawPlan Ordered(string election, string preparedFrom, IEnumerable<SeedSourceSpec> sources,
                                       IEnumerable<PlannedDraw> draws) =>
            new(election, preparedFrom,
                sources.OrderBy(s => Array.IndexOf(SeedSourceSpec.Types, s.Type)).ToList(),
                draws.Select(d => d with { Entries = d.Entries.OrderBy(e => e, TextRules.Comparer).ToList() })
                     .OrderBy(d => d.Name, TextRules.Comparer).ToList());

        public int EntryCount => Draws.Sum(d => d.Entries.Count);
    }

    public static class Draw
    {
        // Changing anything about how the draw works must change this label,
        // so files made by different methods can never be confused.
        public const string Method = "VerifiableDraw v3";

        // A draw's draw seed: the SHA-256 of two lines of UTF-8 text, joined
        // by "\n" with no newline at the end: the method, then the draw's
        // name. Anyone can check it with a standard tool, for example:
        //   printf 'VerifiableDraw v3\nNepean District' | sha256sum
        public static string DrawSeed(string name) => Sha256Hex(Encoding.UTF8.GetBytes(Method + "\n" + name));

        // A draw's own seed: the SHA-256 of three lines: the method, the seed
        // (the combined value of the seed sources, as lowercase hex), then
        // the draw seed (as lowercase hex). For example:
        //   printf 'VerifiableDraw v3\n<seed>\n<draw seed>' | sha256sum
        public static byte[] SeedFor(string seedHex, string drawSeedHex) =>
            SHA256.HashData(Encoding.UTF8.GetBytes(Method + "\n" + seedHex + "\n" + drawSeedHex));

        // Puts a draw's entries in order with the VEC's shuffle, from the
        // draw's own seed. The entries go in in their TextRules order; the
        // first returned is at position 1.
        public static List<string> Order(List<string> entries, byte[] seed)
        {
            int[] order = new BallotDrawHelper().GenerateRandomPositions(entries.Count, seed);
            // order[k] is the number (1, 2, ...) of the entry that goes at
            // position k + 1.
            return order.Select(n => entries[n - 1]).ToList();
        }

        // Writes the draw result. The same inputs always give exactly the
        // same bytes: UTF-8 without a byte order mark, "\n" line endings,
        // parts and draws in a fixed order, and every text value quoted.
        //
        // publishedName and publishedFingerprint identify the published draw
        // file; plan is what it fixes. seed holds the sources' values and the
        // evidence for each.
        public static string WriteResult(string publishedName, string publishedFingerprint, DrawPlan plan,
                                         string version, SharedSeed seed)
        {
            var o = new StringBuilder();
            void Line(string s) => o.Append(s).Append('\n');
            string Q(string s) => TextRules.Q(s);

            Line("# Draw result, made by the draw program from a published draw file.");
            Line("# Don't edit it: any change gives a different fingerprint.");
            Line($"method: {Q(Method)}");
            Line($"version: {Q(version)}");
            Line($"election: {Q(plan.Election)}");
            Line("published_draw_file:");
            Line($"  name: {Q(publishedName)}");
            Line($"  fingerprint: {Q(publishedFingerprint)}");
            Line("seed:");
            seed.WriteEvidence(Line);
            Line("draws:");
            foreach (var draw in plan.Draws)
            {
                string drawSeed = DrawSeed(draw.Name);
                byte[] own = SeedFor(seed.Combined, drawSeed);
                Line($"  {Q(draw.Name)}:");
                Line($"    draw_seed: {Q(drawSeed)}");
                Line($"    seed: {Q(Convert.ToHexStringLower(own))}");
                Line("    order:");
                var order = Order(draw.Entries, own);
                for (int i = 0; i < order.Count; i++)
                {
                    Line($"      - position: {i + 1}");
                    Line($"        entry: {Q(order[i])}");
                }
            }
            return o.ToString();
        }

        public static string Sha256Hex(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

        // A fingerprint file's text, in the form sha256sum -c reads: the
        // fingerprint, two spaces, the file's name, and a line break.
        public static string FingerprintFile(string fingerprint, string fileName) => $"{fingerprint}  {fileName}\n";
    }
}
