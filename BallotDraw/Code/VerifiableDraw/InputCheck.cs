using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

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

        InputCheck(string sha256) { Sha256 = sha256; }

        static readonly string[] TopKeys = { "year", "source", "assembly", "council" };
        static readonly string[] SeatKeys = { "candidates", "note" };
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
