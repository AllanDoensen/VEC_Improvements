using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using VerifiableDraw.Sources;

namespace VerifiableDraw
{
    // Something in a published draw file or a draw result that doesn't hold up.
    public class FileProblemException : Exception
    {
        public FileProblemException(string message) : base(message) { }
    }

    // A published draw file, as read: what it fixes, the version of the
    // program that wrote it, and its fingerprint.
    public record PublishedDraw(DrawPlan Plan, string Version, string Fingerprint);

    // The published draw file: the exact, final statement of a draw, made by
    // the program from a draw request and published before the seed exists.
    //
    // It has one exact form. Write gives it; Read accepts nothing else: it
    // reads the file, checks every value and draw seed, writes the file
    // again from what it read, and requires the same bytes. So a file that
    // Read accepts is exactly what this program writes, and its fingerprint
    // identifies everything in it.
    public static class PublishedDrawFile
    {
        public static string Write(DrawPlan plan, string version)
        {
            var o = new StringBuilder();
            void Line(string s) => o.Append(s).Append('\n');
            string Q(string s) => TextRules.Q(s);

            Line("# Published draw file, made by the draw program from a draw request.");
            Line("# Don't edit it: any change gives a different fingerprint.");
            Line($"method: {Q(Draw.Method)}");
            Line($"version: {Q(version)}");
            Line($"election: {Q(plan.Election)}");
            Line($"prepared_from: {Q(plan.PreparedFrom)}");
            Line("seed:");
            foreach (var s in plan.Sources)
            {
                Line($"  - source: {Q(s.Type)}");
                if (s.Type == "bitcoin")
                    Line($"    height: {s.Height}");
                else
                {
                    Line($"    time: {Q(s.TimeText)}");
                    if (s.Type == "nist")
                        Line($"    window_minutes: {s.WindowMinutes}");
                    if (s.Type == "manual")
                        Line($"    form: {Q(s.Form)}");
                }
            }
            Line("draws:");
            foreach (var d in plan.Draws)
            {
                Line($"  {Q(d.Name)}:");
                Line($"    draw_seed: {Q(Draw.DrawSeed(d.Name))}");
                if (d.Note != null)
                    Line($"    note: {Q(d.Note)}");
                Line("    entries:");
                foreach (var e in d.Entries)
                    Line($"      - {Q(e)}");
            }
            return o.ToString();
        }

        // Reads a published draw file. Throws FileProblemException, saying
        // what is wrong, if it isn't exactly what this program writes.
        public static PublishedDraw Read(byte[] bytes)
        {
            string text = Yaml.Text(bytes, "published draw file");
            var root = Yaml.Root(text, "published draw file");

            string method = Yaml.Str(root, "method");
            string version = Yaml.Str(root, "version");
            if (method != Draw.Method)
                throw new FileProblemException($"The published draw file was made by the method \"{method}\", but this "
                    + $"program uses \"{Draw.Method}\". Use the version of the program that made it ({version}).");

            string election = Tidy(Yaml.Str(root, "election"), "election");
            string preparedFrom = Tidy(Yaml.Str(root, "prepared_from"), "prepared_from");

            var sources = new List<SeedSourceSpec>();
            foreach (var node in Yaml.Seq(root, "seed"))
            {
                string type = Yaml.Str(node, "source");
                SeedSourceSpec spec = type switch
                {
                    "bitcoin" => SeedSourceSpec.Bitcoin(Yaml.Int(node, "height")),
                    "nist" or "drand" or "ethereum" or "manual" => TimeSource(type, node),
                    _ => throw new FileProblemException($"The published draw file names an unknown seed source \"{type}\"."),
                };
                if (sources.Any(s => s.Type == type))
                    throw new FileProblemException($"The published draw file names the {type} seed source twice.");
                sources.Add(spec);
            }
            if (sources.Count == 0)
                throw new FileProblemException("The published draw file names no seed sources.");

            var draws = new List<PlannedDraw>();
            var names = new Dictionary<string, string>();
            foreach (var (keyNode, node) in Yaml.Map(root, "draws"))
            {
                string name = Tidy(Yaml.Scalar(keyNode), "draw name");
                string drawSeed = Yaml.Str(node, "draw_seed");
                if (drawSeed != Draw.DrawSeed(name))
                    throw new FileProblemException($"The draw seed of \"{name}\" is {drawSeed}, but the draw seed of that "
                        + $"name is {Draw.DrawSeed(name)}. The name, or its draw seed, has been changed.");
                Unique(names, name, earlier => $"The draw names \"{earlier}\" and \"{name}\" have the same sort key.");
                string note = Yaml.Has(node, "note") ? Tidy(Yaml.Str(node, "note"), $"note of \"{name}\"") : null;
                var entries = new List<string>();
                var seen = new Dictionary<string, string>();
                foreach (var e in Yaml.Seq(node, "entries"))
                {
                    string entry = Tidy(Yaml.Scalar(e), $"entry in \"{name}\"");
                    Unique(seen, entry, earlier => $"The entries \"{earlier}\" and \"{entry}\" in \"{name}\" have the same sort key.");
                    entries.Add(entry);
                }
                if (entries.Count == 0)
                    throw new FileProblemException($"The draw \"{name}\" has no entries.");
                draws.Add(new PlannedDraw(name, note, entries));
            }
            if (draws.Count == 0)
                throw new FileProblemException("The published draw file has no draws.");

            var plan = DrawPlan.Ordered(election, preparedFrom, sources, draws);
            string expected = Write(plan, version);
            if (expected != text)
                throw new FileProblemException(Yaml.FirstDifference("published draw file", text, expected));
            return new PublishedDraw(plan, version, Draw.Sha256Hex(bytes));
        }

        static SeedSourceSpec TimeSource(string type, YamlNode node)
        {
            string text = Yaml.Str(node, "time");
            if (!SeedSourceSpec.TryParseTime(text, out var time))
                throw new FileProblemException($"The {type} time \"{text}\" isn't a time with its offset from UTC.");
            // Written as FormatTime writes it; if the file wrote it any other
            // way, writing the file again shows the difference.
            var spec = new SeedSourceSpec(type, SeedSourceSpec.FormatTime(time), time, 0);
            if (type == "nist")
            {
                int window = Yaml.Int(node, "window_minutes");
                if (window < 1 || window > 1440)
                    throw new FileProblemException($"The nist window of {window} minutes isn't from 1 to 1440.");
                spec = spec with { WindowMinutes = window };
            }
            if (type == "manual")
                spec = spec with { Form = Tidy(Yaml.Str(node, "form"), "manual draw's form") };
            return spec;
        }

        static string Tidy(string s, string what)
        {
            if (!TextRules.IsTidy(s))
                throw new FileProblemException($"The {what} \"{s}\" isn't tidy, so the program didn't write it.");
            return s;
        }

        static void Unique(Dictionary<string, string> seen, string text, Func<string, string> message)
        {
            string key = TextRules.SortKey(text);
            if (seen.TryGetValue(key, out var earlier))
                throw new FileProblemException(message(earlier));
            seen[key] = text;
        }
    }

    // Reading the files this program writes: one exact form, so anything
    // unexpected is reported, not guessed at.
    static class Yaml
    {
        // The file's text: UTF-8 without a byte order mark, with "\n" line endings.
        public static string Text(byte[] bytes, string what)
        {
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                throw new FileProblemException($"The {what} isn't UTF-8 text.");
            }
            if (text.StartsWith('\uFEFF'))
                throw new FileProblemException($"The {what} starts with a byte order mark, which the program never writes. "
                    + "It has been changed since it was made, perhaps by an editor.");
            if (text.Contains('\r'))
                throw new FileProblemException($"The {what} has Windows line endings (CR LF), which the program never writes. "
                    + "It has been changed since it was made, perhaps when it was copied.");
            return text;
        }

        public static YamlMappingNode Root(string text, string what)
        {
            try
            {
                var stream = new YamlStream();
                stream.Load(new System.IO.StringReader(text));
                return stream.Documents.Single().RootNode as YamlMappingNode
                    ?? throw new FileProblemException($"The file isn't a {what}.");
            }
            catch (Exception e) when (e is YamlException || e is InvalidOperationException)
            {
                throw new FileProblemException($"The file isn't a {what} the program could have written: {e.Message}");
            }
        }

        public static bool Has(YamlNode node, string key) =>
            node is YamlMappingNode m && m.Children.ContainsKey(new YamlScalarNode(key));

        public static YamlNode Child(YamlNode node, params string[] path)
        {
            foreach (var key in path)
            {
                if (node is not YamlMappingNode m || !m.Children.TryGetValue(new YamlScalarNode(key), out var child))
                    throw new FileProblemException($"The file has no \"{key}\" where the program writes one.");
                node = child;
            }
            return node;
        }

        public static string Scalar(YamlNode node) =>
            node is YamlScalarNode s ? s.Value ?? ""
                : throw new FileProblemException("The file has a list or section where the program writes a value.");

        public static string Str(YamlNode node, params string[] path) => Scalar(Child(node, path));

        public static List<YamlNode> Seq(YamlNode node, string key) =>
            Child(node, key) is YamlSequenceNode s ? s.Children.ToList()
                : throw new FileProblemException($"The file's \"{key}\" isn't a list.");

        public static List<KeyValuePair<YamlNode, YamlNode>> Map(YamlNode node, string key) =>
            Child(node, key) is YamlMappingNode m ? m.Children.ToList()
                : throw new FileProblemException($"The file's \"{key}\" isn't a section.");

        static T Number<T>(YamlNode node, string[] path, Func<string, T> parse)
        {
            string text = Str(node, path);
            try
            {
                return parse(text);
            }
            catch (Exception e) when (e is FormatException || e is OverflowException)
            {
                throw new FileProblemException($"The file's \"{path[^1]}\" is \"{text}\", which isn't a number in range.");
            }
        }

        public static int Int(YamlNode n, params string[] path) => Number(n, path, s => int.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture));
        public static uint UInt(YamlNode n, params string[] path) => Number(n, path, s => uint.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture));
        public static ulong ULong(YamlNode n, params string[] path) => Number(n, path, s => ulong.Parse(s, NumberStyles.None, CultureInfo.InvariantCulture));

        // Says where a file first differs from what the program writes.
        public static string FirstDifference(string what, string actual, string expected)
        {
            var a = actual.Split('\n');
            var x = expected.Split('\n');
            int i = 0;
            while (i < a.Length && i < x.Length && a[i] == x[i])
                i++;
            string Shown(string[] lines) => i < lines.Length ? lines[i] : "(end of file)";
            return $"The {what} isn't exactly what the program writes. "
                + $"They differ from line {i + 1}:\n  in the file: {Shown(a)}\n  expected:    {Shown(x)}";
        }
    }
}
