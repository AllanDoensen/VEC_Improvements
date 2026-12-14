using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;
using VerifiableDraw.Sources;

namespace VerifiableDraw
{
    public enum Severity { Error, Note }

    // One thing found by the checks, with where it is in the file.
    public record Problem(Severity Severity, long Line, long Column, string Message)
    {
        public override string ToString() =>
            $"{Line}:{Column}: {(Severity == Severity.Error ? "error" : "note")}: {Message}";
    }

    // Reads an input file and checks it thoroughly. The same checks run
    // before the seed is known (the check command) and at the draw itself,
    // so a file that passes one passes the other.
    //
    // Errors stop a draw. Notes are things worth a person's attention that
    // don't stop it. Every problem in the file is reported, not just the first.
    public class InputCheck
    {
        // The SHA-256 of the file's exact bytes, as lowercase hex.
        public string Sha256 { get; }

        // The seats, in file order. Only meant for drawing when there are no errors.
        public List<Seat> Seats { get; } = new List<Seat>();

        public List<Problem> Problems { get; } = new List<Problem>();

        public IEnumerable<Problem> Errors => Problems.Where(p => p.Severity == Severity.Error);

        public IEnumerable<Problem> Notes => Problems.Where(p => p.Severity == Severity.Note);

        public bool Ok => !Errors.Any();

        // The seed sources named in the file, in file order, or null if the
        // file has no seed section.
        public List<SeedSourceSpec> SeedSources { get; private set; }

        InputCheck(string sha256) { Sha256 = sha256; }

        static readonly string[] TopKeys = { "year", "source", "seed", "assembly", "council" };
        static readonly string[] SeedKeys = { "type", "time", "window_minutes", "height" };
        static readonly string[] SeatKeys = { "candidates", "note" };
        static readonly string[] RegionKeys = { "groups", "ungrouped", "note" };
        static readonly string[] GroupKeys = { "name", "candidates" };
        static readonly string[] CandidateKeys = { "name", "party" };

        public static InputCheck Run(byte[] bytes)
        {
            var check = new InputCheck(Convert.ToHexStringLower(SHA256.HashData(bytes)));
            check.Read(bytes);
            // Report each problem once, in the order they appear in the file.
            var sorted = check.Problems.Distinct().OrderBy(p => p.Line).ThenBy(p => p.Column).ToList();
            check.Problems.Clear();
            check.Problems.AddRange(sorted);
            return check;
        }

        void Error(long line, long column, string message) =>
            Problems.Add(new Problem(Severity.Error, line, column, message));

        void Error(YamlNode node, string message) => Error(node.Start.Line, node.Start.Column, message);

        void Note(YamlNode node, string message) =>
            Problems.Add(new Problem(Severity.Note, node.Start.Line, node.Start.Column, message));

        void Read(byte[] bytes)
        {
            // The exact bytes are what the SHA-256 commits to, so the file
            // must have one form: UTF-8, no byte order mark, "\n" line endings.
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                Error(1, 1, "The file isn't valid UTF-8 text.");
                return;
            }
            if (text.StartsWith('\uFEFF'))
                Error(1, 1, "The file starts with a byte order mark. Save it as UTF-8 without one.");
            if (text.Contains('\r'))
                Error(1, 1, "The file has Windows (CR LF) line endings. Use \"\\n\" line endings only.");

            var yaml = new YamlStream();
            try
            {
                yaml.Load(new System.IO.StringReader(text.TrimStart('\uFEFF')));
            }
            catch (YamlException e)
            {
                // YamlDotNet's message starts with "(Line: .., Col: ..) - (..): ".
                string message = e.Message;
                int at = message.LastIndexOf("): ", StringComparison.Ordinal);
                if (message.StartsWith("(Line", StringComparison.Ordinal) && at >= 0)
                    message = message[(at + 3)..];
                Error(e.Start.Line, e.Start.Column, $"This isn't valid YAML: {message}");
                return;
            }

            if (yaml.Documents.Count == 0)
            {
                Error(1, 1, "The file is empty.");
                return;
            }
            if (yaml.Documents.Count > 1)
                Error(yaml.Documents[1].RootNode, "The file must hold one YAML document only.");

            var document = yaml.Documents[0];
            foreach (var node in document.AllNodes)
            {
                if (!node.Anchor.IsEmpty)
                    Error(node, "YAML anchors and aliases (& and *) aren't allowed. Write every value out in full.");
                if (!node.Tag.IsEmpty && !node.Tag.IsNonSpecific)
                    Error(node, "YAML tags (such as !!str) aren't allowed.");
            }

            if (document.RootNode is not YamlMappingNode root)
            {
                Error(document.RootNode, "The file must be a YAML mapping with keys such as assembly and council.");
                return;
            }

            bool anyHouse = false;
            foreach (var (keyNode, value) in root.Children)
            {
                string key = Key(keyNode);
                switch (key)
                {
                    case "year":
                        if (value is not YamlScalarNode y || y.Style != ScalarStyle.Plain
                            || y.Value.Length != 4 || !y.Value.All(char.IsAsciiDigit))
                            Error(value, "year must be a four-digit year, such as 2026, without quotes.");
                        break;
                    case "source":
                        Text(value, "source");
                        break;
                    case "seed":
                        ReadSeed(value);
                        break;
                    case "assembly":
                        anyHouse = true;
                        ReadHouse(value, "Assembly", "assembly", " District");
                        break;
                    case "council":
                        anyHouse = true;
                        ReadHouse(value, "Council", "council", " Region");
                        break;
                    case null:
                        break;
                    default:
                        Error(keyNode, $"Unknown key \"{key}\". The keys allowed here are {List(TopKeys)}.");
                        break;
                }
            }
            if (!anyHouse)
                Error(root, "The file has no seats. It needs an assembly or council section, or both.");
        }

        // The seed section: a list of public random sources. A NIST source has
        // a time (with a time zone) and, optionally, a window in minutes.
        // drand and Ethereum sources have a time and no window. A Bitcoin
        // source has a block height, and no window.
        void ReadSeed(YamlNode node)
        {
            SeedSources = new List<SeedSourceSpec>();
            if (node is not YamlSequenceNode items || items.Children.Count == 0)
            {
                Error(node, "seed must list at least one source, each with a type, and a time or a height.");
                return;
            }
            foreach (var item in items.Children)
            {
                if (item is not YamlMappingNode fields)
                {
                    Error(item, "Each seed source must have a type, written as: - type: \"nist\"");
                    continue;
                }
                string type = null, timeText = null;
                DateTimeOffset? time = null;
                int? window = null, height = null;
                YamlNode typeNode = null, timeNode = null, windowNode = null, heightNode = null;
                bool bad = false;
                foreach (var (keyNode, value) in fields.Children)
                {
                    switch (Key(keyNode))
                    {
                        case "type":
                            typeNode = value;
                            type = Text(value, "The seed source's type");
                            if (type != null && !SeedSourceSpec.Types.Contains(type))
                            {
                                Error(value, $"\"{type}\" isn't a seed source this program knows. "
                                    + $"Use {string.Join(" or ", SeedSourceSpec.Types.Select(t => $"\"{t}\""))}.");
                                bad = true;
                            }
                            break;
                        case "time":
                            timeNode = value;
                            timeText = Text(value, "The seed source's time");
                            if (timeText != null && SeedSourceSpec.TryParseTime(timeText, out var t))
                                time = t;
                            else
                            {
                                if (timeText != null)
                                    Error(value, $"The time \"{timeText}\" must be ISO 8601 with a time zone, "
                                        + "for example \"2026-11-09T12:30:00+11:00\".");
                                bad = true;
                            }
                            break;
                        case "window_minutes":
                            windowNode = value;
                            window = Number(value, 1, 1440, "window_minutes must be a whole number of minutes from 1 to 1440, without quotes.");
                            bad |= window == null;
                            break;
                        case "height":
                            heightNode = value;
                            height = Number(value, 1, int.MaxValue, "height must be a Bitcoin block number, such as 980200, without quotes.");
                            bad |= height == null;
                            break;
                        case null:
                            bad = true;
                            break;
                        default:
                            Error(keyNode, $"Unknown key \"{Key(keyNode)}\" for a seed source. The keys allowed here are {List(SeedKeys)}.");
                            bad = true;
                            break;
                    }
                }
                if (typeNode == null)
                {
                    Error(item, "A seed source has no type.");
                    continue;
                }
                if (type == "nist")
                {
                    if (timeNode == null)
                        Error(item, "A nist seed source needs a time.");
                    if (heightNode != null)
                        Error(heightNode, "A nist seed source has a time, not a height.");
                }
                else if (type == "drand" || type == "ethereum")
                {
                    if (timeNode == null)
                        Error(item, $"A {type} seed source needs a time.");
                    if (heightNode != null)
                        Error(heightNode, $"A {type} seed source has a time, not a height.");
                    if (windowNode != null)
                        Error(windowNode, $"A {type} seed source has no window: its value for a time can't change, "
                            + "so the draw waits for it.");
                }
                else if (type == "bitcoin")
                {
                    if (heightNode == null)
                        Error(item, "A bitcoin seed source needs a height: the number of a block that hasn't been mined "
                            + "when this file's SHA-256 is published.");
                    if (timeNode != null)
                        Error(timeNode, "A bitcoin seed source is named by its height, not a time. A block's time is set "
                            + "by its miner, so it can't be relied on.");
                    if (windowNode != null)
                        Error(windowNode, "A bitcoin seed source has no window: block " + (height?.ToString() ?? "N")
                            + " always comes, so the draw waits for it. A window would let its miner choose to have Bitcoin left out.");
                }
                if (bad || type == null || Problems.Any(p => p.Severity == Severity.Error && p.Line >= item.Start.Line && p.Line <= item.End.Line))
                    continue;
                var spec = type switch
                {
                    "bitcoin" => SeedSourceSpec.Bitcoin(height.Value),
                    "nist" => SeedSourceSpec.Nist(timeText, time.Value, window ?? SeedSourceSpec.DefaultWindowMinutes),
                    _ => SeedSourceSpec.AtTime(type, timeText, time.Value),
                };
                if (SeedSources.Any(o => o.Type == spec.Type && o.Time == spec.Time && o.Height == spec.Height))
                    Error(item, $"The seed source {spec.Name} is listed twice.");
                else
                    SeedSources.Add(spec);
            }
        }

        // A plain whole number from min to max, written the usual way (no
        // quotes, signs or leading zeros). Null (after reporting it) if not.
        int? Number(YamlNode node, int min, int max, string message)
        {
            if (node is YamlScalarNode n && n.Style == ScalarStyle.Plain
                && int.TryParse(n.Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int value)
                && value >= min && value <= max && n.Value == value.ToString(System.Globalization.CultureInfo.InvariantCulture))
                return value;
            Error(node, message);
            return null;
        }

        void ReadHouse(YamlNode node, string house, string key, string suffix)
        {
            if (node is not YamlMappingNode seats || seats.Children.Count == 0)
            {
                Error(node, $"{key} must list at least one seat.");
                return;
            }
            foreach (var (seatKey, seatValue) in seats.Children)
            {
                string name = Text(seatKey, "The seat name");
                if (name == null)
                    continue;
                if (!name.EndsWith(suffix, StringComparison.Ordinal) || name.Length == suffix.Length)
                    Error(seatKey, $"The seat \"{name}\" is under {key}, so its name must end in \"{suffix.Trim()}\", "
                        + $"for example \"{(house == "Assembly" ? "Albert Park District" : "Northern Victoria Region")}\".");
                if (house == "Council")
                {
                    var region = ReadRegion(seatValue, name);
                    if (region != null)
                        Seats.Add(new Seat(house, name, region.Value.Ungrouped, region.Value.Groups));
                    continue;
                }
                var candidates = ReadSeat(seatValue, name);
                if (candidates != null)
                    Seats.Add(new Seat(house, name, candidates));
            }
        }

        List<Candidate> ReadSeat(YamlNode node, string seat)
        {
            if (node is not YamlMappingNode fields)
            {
                Error(node, $"The seat \"{seat}\" must have a candidates list.");
                return null;
            }
            YamlNode list = null;
            foreach (var (keyNode, value) in fields.Children)
            {
                switch (Key(keyNode))
                {
                    case "candidates": list = value; break;
                    case "note": Text(value, $"The note for \"{seat}\""); break;
                    case null: break;
                    default:
                        Error(keyNode, $"Unknown key \"{Key(keyNode)}\" in the seat \"{seat}\". The keys allowed here are {List(SeatKeys)}.");
                        break;
                }
            }
            if (list == null)
            {
                Error(node, $"The seat \"{seat}\" has no candidates list.");
                return null;
            }
            if (list is not YamlSequenceNode items || items.Children.Count == 0)
            {
                Error(list, $"The seat \"{seat}\" must list at least one candidate.");
                return null;
            }

            var candidates = new List<Candidate>();
            var nodes = new List<YamlNode>();
            foreach (var item in items.Children)
            {
                var candidate = ReadCandidate(item, seat);
                if (candidate != null)
                {
                    candidates.Add(candidate);
                    nodes.Add(item);
                }
            }
            CheckOrder(seat, candidates, nodes);
            return candidates;
        }

        // A region: its groups, each with its candidates in the order the
        // group lodged them, and its ungrouped candidates, in CandidateOrder.
        // Either may be left out, but not both. Groups are listed in
        // GroupOrder. No candidate may appear twice in the region.
        (List<Group> Groups, List<Candidate> Ungrouped)? ReadRegion(YamlNode node, string seat)
        {
            if (node is not YamlMappingNode fields)
            {
                Error(node, $"The region \"{seat}\" must have groups, ungrouped candidates, or both.");
                return null;
            }
            YamlNode groupsNode = null, ungroupedNode = null;
            foreach (var (keyNode, value) in fields.Children)
            {
                switch (Key(keyNode))
                {
                    case "groups": groupsNode = value; break;
                    case "ungrouped": ungroupedNode = value; break;
                    case "note": Text(value, $"The note for \"{seat}\""); break;
                    case "candidates":
                        Error(keyNode, $"A region's draw is of its groups, then its ungrouped candidates, so \"{seat}\" "
                            + "lists groups and ungrouped, not candidates.");
                        break;
                    case null: break;
                    default:
                        Error(keyNode, $"Unknown key \"{Key(keyNode)}\" in the region \"{seat}\". The keys allowed here are {List(RegionKeys)}.");
                        break;
                }
            }
            if (groupsNode == null && ungroupedNode == null)
            {
                Error(node, $"The region \"{seat}\" has no groups and no ungrouped candidates.");
                return null;
            }

            var all = new List<(Candidate Candidate, YamlNode Node)>();
            var groups = new List<Group>();
            var groupNodes = new List<YamlNode>();
            if (groupsNode != null)
            {
                if (groupsNode is not YamlSequenceNode items || items.Children.Count == 0)
                    Error(groupsNode, $"The groups in \"{seat}\" must be a list of at least one group. Leave groups out if there are none.");
                else
                    foreach (var item in items.Children)
                    {
                        var group = ReadGroup(item, seat, all);
                        if (group != null)
                        {
                            groups.Add(group);
                            groupNodes.Add(item);
                        }
                    }
            }
            var ungrouped = new List<Candidate>();
            if (ungroupedNode != null)
            {
                if (ungroupedNode is not YamlSequenceNode items || items.Children.Count == 0)
                    Error(ungroupedNode, $"The ungrouped candidates in \"{seat}\" must be a list of at least one candidate. Leave ungrouped out if there are none.");
                else
                {
                    var nodes = new List<YamlNode>();
                    foreach (var item in items.Children)
                    {
                        var candidate = ReadCandidate(item, seat);
                        if (candidate != null)
                        {
                            ungrouped.Add(candidate);
                            nodes.Add(item);
                            all.Add((candidate, item));
                        }
                    }
                    CheckOrder(seat, ungrouped, nodes);
                }
            }

            // Groups must be in GroupOrder, and no group name used twice.
            for (int i = 1; i < groups.Count; i++)
            {
                int c = GroupOrder.Compare(groups[i - 1], groups[i]);
                if (c > 0)
                    Error(groupNodes[i], $"Groups in \"{seat}\" aren't in order: {GroupOrder.Describe(groups[i])} must come before "
                        + $"{GroupOrder.Describe(groups[i - 1])}. Named groups come first, alphabetically by name, then groups "
                        + "without a name, alphabetically by their first candidate.");
            }
            foreach (var same in groups.Select((g, i) => (g, i)).Where(x => x.g.Name != null).GroupBy(x => x.g.Name).Where(x => x.Count() > 1))
                Error(groupNodes[same.Skip(1).First().i], $"The group \"{same.Key}\" is listed twice in \"{seat}\".");

            // No candidate twice anywhere in the region. (Within the ungrouped
            // list, CheckOrder has already reported it.)
            var seen = new HashSet<Candidate>();
            int firstUngrouped = all.Count - ungrouped.Count;
            for (int i = 0; i < all.Count; i++)
                if (!seen.Add(all[i].Candidate) && !(i >= firstUngrouped && ungrouped.Count(c => c == all[i].Candidate) > 1))
                    Error(all[i].Node, $"\"{all[i].Candidate.Name}\"{PartyText(all[i].Candidate)} is listed twice in \"{seat}\".");

            if (groups.Count == 0 && ungrouped.Count == 0)
                return null;
            return (groups, ungrouped);
        }

        Group ReadGroup(YamlNode node, string seat, List<(Candidate, YamlNode)> all)
        {
            if (node is not YamlMappingNode fields)
            {
                Error(node, $"Each group in \"{seat}\" must have a name line and a candidates list.");
                return null;
            }
            string name = null;
            bool hasName = false;
            YamlNode list = null;
            foreach (var (keyNode, value) in fields.Children)
            {
                switch (Key(keyNode))
                {
                    case "name": hasName = true; name = GroupName(value, seat); break;
                    case "candidates": list = value; break;
                    case null: break;
                    default:
                        Error(keyNode, $"Unknown key \"{Key(keyNode)}\" for a group in \"{seat}\". The keys allowed here are {List(GroupKeys)}.");
                        break;
                }
            }
            if (!hasName)
                Error(node, $"Each group in \"{seat}\" needs a name line. For a group without a name, write name: with nothing after it.");
            if (list is not YamlSequenceNode items || items.Children.Count == 0)
            {
                Error(list ?? node, $"Each group in \"{seat}\" must list at least one candidate.");
                return null;
            }
            var candidates = new List<Candidate>();
            foreach (var item in items.Children)
            {
                var candidate = ReadCandidate(item, seat);
                if (candidate != null)
                {
                    candidates.Add(candidate);
                    all.Add((candidate, item));
                }
            }
            // A group's candidates stay in the order the group lodged them:
            // that order isn't drawn, so it isn't checked.
            return candidates.Count == 0 ? null : new Group(name, candidates);
        }

        // A group's name: text in double quotes, or nothing at all (name: with
        // nothing after it) for a group without a name. That's the one way to
        // write "no name": ~, null and "" are errors, so the file has one form.
        string GroupName(YamlNode node, string seat)
        {
            const string NoName = "For a group without a name, write name: with nothing after it.";
            if (node is YamlScalarNode s)
            {
                if (s.Style == ScalarStyle.Plain && s.Value == "")
                    return null;
                if (s.Style == ScalarStyle.Plain && (s.Value == "~" || s.Value.Equals("null", StringComparison.OrdinalIgnoreCase)))
                {
                    Error(node, $"A group in \"{seat}\" has name: {s.Value}. {NoName}");
                    return null;
                }
                if (s.Style == ScalarStyle.DoubleQuoted && s.Value == "")
                {
                    Error(node, $"A group in \"{seat}\" has an empty name in quotes. {NoName}");
                    return null;
                }
            }
            return Text(node, "The group's name");
        }

        Candidate ReadCandidate(YamlNode node, string seat)
        {
            if (node is not YamlMappingNode fields)
            {
                Error(node, $"Each candidate in \"{seat}\" must have a name, written as: - name: \"SURNAME, Given\"");
                return null;
            }
            string name = null, party = null;
            bool hasName = false;
            foreach (var (keyNode, value) in fields.Children)
            {
                switch (Key(keyNode))
                {
                    case "name": hasName = true; name = Text(value, "The candidate's name"); break;
                    case "party": party = Text(value, "The party"); break;
                    case null: break;
                    default:
                        Error(keyNode, $"Unknown key \"{Key(keyNode)}\" for a candidate in \"{seat}\". The keys allowed here are {List(CandidateKeys)}.");
                        break;
                }
            }
            if (!hasName)
                Error(node, $"A candidate in \"{seat}\" has no name.");
            return name == null ? null : new Candidate(name, party);
        }

        // Candidates must be in CandidateOrder, with no candidate listed twice.
        void CheckOrder(string seat, List<Candidate> candidates, List<YamlNode> nodes)
        {
            for (int i = 1; i < candidates.Count; i++)
            {
                Candidate before = candidates[i - 1], after = candidates[i];
                int c = CandidateOrder.Compare(before, after);
                if (c == 0)
                    Error(nodes[i], $"\"{after.Name}\"{PartyText(after)} is listed twice in \"{seat}\".");
                else if (c > 0)
                    Error(nodes[i], $"Candidates in \"{seat}\" aren't in alphabetical order: \"{after.Name}\" must come before \"{before.Name}\".");
            }
            // The same name twice is allowed when the parties differ, but
            // it's unusual, so it's worth a person checking.
            foreach (var group in candidates.Select((c, i) => (c, i)).GroupBy(x => x.c.Name).Where(g => g.Count() > 1))
            {
                var parties = group.Select(x => x.c.Party == null ? "no party" : $"\"{x.c.Party}\"").Distinct().ToList();
                if (parties.Count == group.Count())
                    Note(nodes[group.First().i], $"\"{group.Key}\" appears {group.Count()} times in \"{seat}\", with different parties ({string.Join(", ", parties)}). They're ordered by party.");
            }
        }

        static string PartyText(Candidate c) => c.Party == null ? " (no party)" : $" ({c.Party})";

        // A key must be plain text. Returns null (after reporting it) if not.
        string Key(YamlNode node)
        {
            if (node is YamlScalarNode s && s.Style == ScalarStyle.Plain)
                return s.Value;
            Error(node, "Keys such as assembly, candidates and name must be written plainly, without quotes.");
            return null;
        }

        // A text value: in double quotes, and tidy. Returns null (after
        // reporting it) if it isn't text at all.
        string Text(YamlNode node, string what)
        {
            if (node is not YamlScalarNode s)
            {
                Error(node, $"{what} must be text in double quotes.");
                return null;
            }
            if (s.Style != ScalarStyle.DoubleQuoted)
            {
                Error(node, $"{what} must be in double quotes, like \"this\".");
                if (s.Style == ScalarStyle.Plain && (s.Value is "" or "~" || s.Value.Equals("null", StringComparison.OrdinalIgnoreCase)))
                    return null; // YAML reads these as "nothing", not as text
            }
            foreach (string problem in TextProblems(s.Value))
                Error(node, $"{what} \"{s.Value}\" {problem}.");
            return s.Value;
        }

        // What's wrong with a piece of text, if anything. Text must have one
        // exact form, so that text which looks the same is the same.
        public static IEnumerable<string> TextProblems(string s)
        {
            if (s.Length == 0)
            {
                yield return "is empty";
                yield break;
            }
            if (s.Any(char.IsControl))
                yield return "contains a control character, such as a tab or line break";
            else if (s.Any(c => char.IsWhiteSpace(c) && c != ' '))
                yield return "contains an unusual space character; use ordinary spaces only";
            if (s[0] == ' ' || s[^1] == ' ')
                yield return "starts or ends with a space";
            if (s.Contains("  ", StringComparison.Ordinal))
                yield return "contains two spaces in a row";
            bool validUnicode = true;
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1])) i++;
                else if (char.IsSurrogate(s[i])) validUnicode = false;
            }
            if (!validUnicode)
                yield return "contains an invalid Unicode character";
            else if (!s.IsNormalized(NormalizationForm.FormC))
                yield return "isn't in Unicode normal form C (NFC): some letters are written as a letter plus a separate accent";
        }

        static string List(string[] keys) =>
            string.Join(", ", keys[..^1]) + " and " + keys[^1];
    }
}
