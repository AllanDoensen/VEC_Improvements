using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using VerifiableDraw.Sources;

namespace VerifiableDraw
{
    // One thing wrong in a draw request, with where it is in the file.
    public record Problem(long Line, long Column, string Message)
    {
        public override string ToString() => $"{Line}:{Column}: error: {Message}";
    }

    // Reads a draw request: the file VEC staff write. It is forgiving about
    // how things are written (quotes, spaces, order, Windows line endings),
    // and strict about what they mean. Every problem in the file is reported,
    // not just the first. A request with no problems gives a DrawPlan, from
    // which the published draw file is written.
    //
    // A draw request has four sections:
    //
    //   election: 2026 Nepean District By-election
    //   prepared_from: VEC Nepean District by-election results page
    //   seed:
    //     nist: 2026-04-10 13:00        Melbourne time, YYYY-MM-DD HH:MM
    //     nist_window_minutes: 15       optional; 1 to 1440; 15 if left out
    //     bitcoin: 944417               a block number
    //     drand: 2026-04-10 13:00
    //     ethereum: 2026-04-10 13:00
    //     manual: 2026-04-10 12:30      a public manual draw: its time, and
    //     manual_form: 10 balls ...     the VEC's description of it (required)
    //   draws:
    //     Nepean District:              a draw name, then its entries
    //       - ANGELICO, Peter (Libertarian)
    //       - ...
    //     Narracan District:            or a draw with a note
    //       note: ...
    //       entries:
    //         - ...
    //
    // Every value is text, read exactly as written, then tidied (TextRules).
    // A value must be on one line. A value written without quotes must start
    // with a letter or a digit, so that YAML can't read it as something else.
    public class DrawRequest
    {
        public List<Problem> Problems { get; } = new();

        public bool Ok => Problems.Count == 0;

        // What the request sets out, in its fixed order. Null unless Ok.
        public DrawPlan Plan { get; private set; }

        static readonly string[] TopKeys = { "election", "prepared_from", "seed", "draws" };
        static readonly string[] SeedKeys = { "nist", "nist_window_minutes", "bitcoin", "drand", "ethereum", "manual", "manual_form" };
        static readonly string[] DrawKeys = { "note", "entries" };

        // melbourne is the time zone the request's times are in. Leave it
        // out for this computer's own time zone data for Melbourne.
        public static DrawRequest Read(byte[] bytes, TimeZoneInfo melbourne = null)
        {
            var request = new DrawRequest();
            request.ReadFile(bytes, melbourne);
            var sorted = request.Problems.Distinct().OrderBy(p => p.Line).ThenBy(p => p.Column).ToList();
            request.Problems.Clear();
            request.Problems.AddRange(sorted);
            if (!request.Ok)
                request.Plan = null;
            return request;
        }

        // This computer's time zone data for Melbourne, or null if it has none.
        public static TimeZoneInfo Melbourne()
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("Australia/Melbourne");
            }
            catch (Exception e) when (e is TimeZoneNotFoundException || e is InvalidTimeZoneException)
            {
                return null;
            }
        }

        void Error(long line, long column, string message) => Problems.Add(new Problem(line, column, message));

        void Error(YamlNode node, string message) => Error(node.Start.Line, node.Start.Column, message);

        void ReadFile(byte[] bytes, TimeZoneInfo melbourne)
        {
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                Error(1, 1, "The file isn't UTF-8 text. Save it in UTF-8 encoding.");
                return;
            }
            // Forgiving: a byte order mark and Windows line endings are fine.
            text = text.TrimStart('\uFEFF').Replace("\r\n", "\n");

            var yaml = new YamlStream();
            try
            {
                yaml.Load(new System.IO.StringReader(text));
            }
            catch (YamlException e)
            {
                // YamlDotNet's message starts with "(Line: .., Col: ..) - (..): ".
                string message = e.Message;
                int at = message.LastIndexOf("): ", StringComparison.Ordinal);
                if (message.StartsWith("(Line", StringComparison.Ordinal) && at >= 0)
                    message = message[(at + 3)..];
                if (message.StartsWith("Duplicate key ", StringComparison.Ordinal))
                    Error(e.Start.Line, e.Start.Column, $"\"{message["Duplicate key ".Length..]}\" is listed twice. "
                        + "Each draw name and each label can be used only once.");
                else
                    Error(e.Start.Line, e.Start.Column, $"This isn't valid YAML: {message} "
                        + "Check the indentation, and that any value with a colon and a space, or a space and #, is in double quotes.");
                return;
            }

            if (yaml.Documents.Count == 0)
            {
                Error(1, 1, "The file is empty.");
                return;
            }
            if (yaml.Documents.Count > 1)
                Error(yaml.Documents[1].RootNode, "The file must hold one draw request only. Remove the line with ---.");

            var document = yaml.Documents[0];
            foreach (var node in document.AllNodes)
            {
                if (!node.Anchor.IsEmpty)
                    Error(node, "YAML anchors and aliases (& and *) aren't allowed. Write every value out in full, "
                        + "or put it in double quotes.");
                if (!node.Tag.IsEmpty && !node.Tag.IsNonSpecific)
                    Error(node, "YAML tags (such as !!str) aren't allowed. If the value starts with !, put it in double quotes.");
            }

            if (document.RootNode is not YamlMappingNode root)
            {
                Error(document.RootNode, "The draw request must have the sections election, prepared_from, seed and draws.");
                return;
            }

            string election = null, preparedFrom = null;
            List<SeedSourceSpec> sources = null;
            List<PlannedDraw> draws = null;
            var seen = new HashSet<string>();
            foreach (var (keyNode, value) in root.Children)
            {
                string key = Label(keyNode);
                if (key != null)
                    seen.Add(key);
                switch (key)
                {
                    case "election": election = Value(value, "The election"); break;
                    case "prepared_from": preparedFrom = Value(value, "prepared_from"); break;
                    case "seed": sources = ReadSeed(value, melbourne); break;
                    case "draws": draws = ReadDraws(value); break;
                    case null: break;
                    default:
                        Error(keyNode, $"Unknown section \"{key}\". The sections are {List(TopKeys)}.");
                        break;
                }
            }
            foreach (var key in TopKeys.Where(k => !seen.Contains(k)))
                Error(root, $"The draw request has no {key} section. It needs all four: {List(TopKeys)}.");

            if (Ok)
                Plan = DrawPlan.Ordered(election, preparedFrom, sources, draws);
        }

        // ------------------------------------------------------- the seed

        List<SeedSourceSpec> ReadSeed(YamlNode node, TimeZoneInfo melbourne)
        {
            var sources = new List<SeedSourceSpec>();
            if (node is not YamlMappingNode fields || fields.Children.Count == 0)
            {
                Error(node, "seed must name at least one seed source, each on its own line, such as: nist: 2026-11-09 16:00");
                return sources;
            }
            int? window = null;
            YamlNode windowNode = null, manualNode = null, formNode = null;
            string form = null;
            bool hasNist = false;
            foreach (var (keyNode, value) in fields.Children)
            {
                string key = Label(keyNode);
                switch (key)
                {
                    case "nist":
                    case "drand":
                    case "ethereum":
                    case "manual":
                        hasNist |= key == "nist";
                        if (key == "manual")
                            manualNode = keyNode;
                        var time = Time(value, key, ref melbourne);
                        if (time != null)
                            sources.Add(new SeedSourceSpec(key, SeedSourceSpec.FormatTime(time.Value), time.Value, 0));
                        break;
                    case "nist_window_minutes":
                        windowNode = value;
                        window = Number(value, 1, 1440, "nist_window_minutes must be a whole number of minutes from 1 to 1440, such as 15.");
                        break;
                    case "manual_form":
                        formNode = keyNode;
                        form = Value(value, "manual_form");
                        break;
                    case "bitcoin":
                        int? height = Number(value, 1, int.MaxValue, "bitcoin must be the number of a Bitcoin block, "
                            + "written without commas, such as 975140.");
                        if (height != null)
                            sources.Add(SeedSourceSpec.Bitcoin(height.Value));
                        break;
                    case null:
                        break;
                    default:
                        Error(keyNode, $"Unknown seed source \"{key}\". The labels allowed here are {List(SeedKeys)}.");
                        break;
                }
            }
            if (windowNode != null && !hasNist)
                Error(windowNode, "nist_window_minutes is for a nist source, but seed names no nist source.");
            // A public manual draw needs the VEC's description of it, so the
            // published draw file says in advance what will be drawn.
            if (manualNode != null && formNode == null)
                Error(manualNode, "A manual draw needs manual_form: the VEC's description of the draw, "
                    + "such as: manual_form: 10 balls drawn from 40, numbered 1 to 40, in the order drawn");
            if (formNode != null && manualNode == null)
                Error(formNode, "manual_form is for a manual draw, but seed names no manual draw.");
            return sources.Select(s => s.Type switch
            {
                "nist" => s with { WindowMinutes = window ?? SeedSourceSpec.DefaultWindowMinutes },
                "manual" => s with { Form = form },
                _ => s,
            }).ToList();
        }

        static readonly Regex TimeForm = new(@"^\d{4}-\d{2}-\d{2} \d{2}:\d{2}$");

        // A Melbourne local time, YYYY-MM-DD HH:MM, as an exact time with its
        // offset from UTC. Which offset applies on the day comes from the
        // computer's time zone data, not from rules in this program.
        DateTimeOffset? Time(YamlNode node, string source, ref TimeZoneInfo melbourne)
        {
            string text = Scalar(node, $"The {source} time");
            if (text == null)
                return null;
            text = text.Trim();
            if (!TimeForm.IsMatch(text) || !DateTime.TryParseExact(text, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var local))
            {
                Error(node, $"The {source} time \"{text}\" must be a Melbourne date and time, written YYYY-MM-DD HH:MM "
                    + "with the 24-hour clock and no time zone, such as 2026-11-09 16:00.");
                return null;
            }
            melbourne ??= Melbourne();
            if (melbourne == null)
            {
                Error(node, "This computer has no time zone data for Melbourne (Australia/Melbourne), "
                    + "so the time can't be converted. Install the time zone data, or use another computer.");
                return null;
            }
            if (melbourne.IsInvalidTime(local))
            {
                Error(node, $"The {source} time \"{text}\" doesn't exist in Melbourne: the clocks go forward that night. "
                    + "Choose another time.");
                return null;
            }
            if (melbourne.IsAmbiguousTime(local))
            {
                Error(node, $"The {source} time \"{text}\" happens twice in Melbourne: the clocks go back that night. "
                    + "Choose another time.");
                return null;
            }
            return new DateTimeOffset(local, melbourne.GetUtcOffset(local));
        }

        // A whole number from min to max, written with digits only. Null
        // (after reporting it) if not.
        int? Number(YamlNode node, int min, int max, string message)
        {
            string text = node is YamlScalarNode s && s.Start.Line == s.End.Line ? s.Value.Trim() : null;
            if (text != null && text.Length > 0 && text.All(char.IsAsciiDigit)
                && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value)
                && value >= min && value <= max)
                return value;
            Error(node, message);
            return null;
        }

        // ------------------------------------------------------ the draws

        List<PlannedDraw> ReadDraws(YamlNode node)
        {
            var draws = new List<PlannedDraw>();
            if (node is not YamlMappingNode items || items.Children.Count == 0)
            {
                Error(node, "draws must list at least one draw: its name, then its entries beneath it.");
                return draws;
            }
            var names = new List<(string Name, YamlNode Node)>();
            foreach (var (keyNode, value) in items.Children)
            {
                string name = Value(keyNode, "The draw name");
                if (name == null)
                    continue;
                names.Add((name, keyNode));
                var draw = ReadDraw(name, value, keyNode);
                if (draw != null)
                    draws.Add(draw);
            }
            Distinct(names, (a, b) => a == b
                ? $"The draw name \"{b}\" is used twice."
                : $"The draw names \"{a}\" and \"{b}\" differ only in capitals or accents. Every draw name must be "
                  + "different in more than that.");
            return draws;
        }

        PlannedDraw ReadDraw(string name, YamlNode value, YamlNode nameNode)
        {
            YamlNode entriesNode = value;
            string note = null;
            if (value is YamlMappingNode fields)
            {
                entriesNode = null;
                foreach (var (keyNode, v) in fields.Children)
                {
                    switch (Label(keyNode))
                    {
                        case "note": note = Value(v, $"The note for \"{name}\""); break;
                        case "entries": entriesNode = v; break;
                        case null: break;
                        default:
                            Error(keyNode, $"Unknown label \"{Label(keyNode)}\" in the draw \"{name}\". "
                                + $"Under a draw's name, the labels allowed are {List(DrawKeys)}, or the entries on their own.");
                            break;
                    }
                }
                if (entriesNode == null)
                {
                    Error(value, $"The draw \"{name}\" has no entries: list them under entries:.");
                    return null;
                }
            }
            if (entriesNode is YamlScalarNode s && s.Value == "" && s.Style == ScalarStyle.Plain)
            {
                Error(entriesNode == value ? nameNode : entriesNode, $"The draw \"{name}\" has no entries.");
                return null;
            }
            if (entriesNode is not YamlSequenceNode list || list.Children.Count == 0)
            {
                Error(entriesNode, $"The entries of the draw \"{name}\" must be a list, each entry on its own line "
                    + "starting with a hyphen and a space: - SMITH, Jane");
                return null;
            }
            var entries = new List<(string Name, YamlNode Node)>();
            foreach (var item in list.Children)
            {
                string entry = Value(item, $"An entry in \"{name}\"");
                if (entry != null)
                    entries.Add((entry, item));
            }
            Distinct(entries, (a, b) => a == b
                ? $"\"{b}\" is listed twice in the draw \"{name}\"."
                : $"\"{a}\" and \"{b}\" in the draw \"{name}\" differ only in capitals or accents. Every entry in a "
                  + "draw must be different in more than that.");
            return new PlannedDraw(name, note, entries.Select(e => e.Name).ToList());
        }

        // Reports each text whose sort key is the same as an earlier one's.
        void Distinct(List<(string Text, YamlNode Node)> items, Func<string, string, string> message)
        {
            var first = new Dictionary<string, string>();
            foreach (var (text, node) in items)
            {
                string key = TextRules.SortKey(text);
                if (first.TryGetValue(key, out var earlier))
                    Error(node, message(earlier, text));
                else
                    first[key] = text;
            }
        }

        // ------------------------------------------------------ the values

        // The text of a value, as written: one line, with no YAML surprises.
        // Null (after reporting it) if it isn't usable.
        string Scalar(YamlNode node, string what)
        {
            if (node is not YamlScalarNode s)
            {
                Error(node, $"{what} must be a single value on one line, not a list or a section.");
                return null;
            }
            if (s.Style == ScalarStyle.Literal || s.Style == ScalarStyle.Folded || s.Start.Line != s.End.Line)
            {
                Error(node, $"{what} must be on one line.");
                return null;
            }
            if (s.Style == ScalarStyle.Plain && s.Value.Length > 0)
            {
                var first = Rune.GetRuneAt(s.Value, 0);
                if (!Rune.IsLetterOrDigit(first))
                {
                    Error(node, $"{what} \"{s.Value}\" starts with \"{first}\", so it must be in double quotes.");
                    return null;
                }
            }
            return s.Value;
        }

        // A text value, tidied. Null (after reporting it) if it isn't usable.
        string Value(YamlNode node, string what)
        {
            string raw = Scalar(node, what);
            if (raw == null)
                return null;
            string tidied = TextRules.Tidy(raw, out string problem);
            if (tidied == null)
                Error(node, raw.Length == 0 ? $"{what} is empty." : $"{what} \"{raw}\" {problem}.");
            return tidied;
        }

        // A label, such as election or nist. Null (after reporting it) if it
        // isn't plain text.
        string Label(YamlNode node)
        {
            if (node is YamlScalarNode s && s.Style != ScalarStyle.Literal && s.Style != ScalarStyle.Folded)
                return s.Value.Trim();
            Error(node, "A label, such as election or nist, must be plain text.");
            return null;
        }

        static string List(string[] keys) =>
            string.Join(", ", keys[..^1]) + " and " + keys[^1];
    }
}
