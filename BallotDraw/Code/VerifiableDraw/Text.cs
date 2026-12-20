using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VerifiableDraw
{
    // The rules for text: how a draw name, an entry or a note is tidied, and
    // the fixed order that draws and entries are put in. Both are part of the
    // method: every implementation must tidy and order text exactly like this.
    //
    // Tidying: spaces at the start and end are removed, two or more spaces
    // in a row become one, and the text is put in Unicode normal form C (NFC),
    // so that text which looks the same is the same. A tab, a line break, any
    // other control character, a space character other than the ordinary
    // space, an invisible formatting character (Unicode general category Cf,
    // such as a zero-width space), or an invalid Unicode character is an
    // error, not tidied.
    //
    // Order: two texts are compared by their sort keys. The sort key of a
    // text is made by decomposing it (Unicode NFKD), removing every
    // non-spacing mark (Unicode general category Mn), and lowercasing every
    // character (Unicode simple lowercase mapping). Sort keys are compared by
    // Unicode code point, and the first difference decides; if one is the
    // start of the other, the shorter comes first. So case and accents don't
    // matter: "McLEAN" sorts as "mclean", "DOLEJŠÍ" as "dolejsi", and
    // "de BONO" comes before "DOLAN". Two texts with the same sort key can't
    // be in the same list: that is an error, so the sort key alone decides.
    public static class TextRules
    {
        // Tidies text. Returns the tidied text, or null with the problem (to
        // follow the text in a message, as in "... contains a tab").
        public static string Tidy(string s, out string problem)
        {
            problem = Problem(s);
            if (problem != null)
                return null;
            var b = new StringBuilder(s.Length);
            foreach (char c in s.Trim(' '))
                if (c != ' ' || b.Length == 0 || b[^1] != ' ')
                    b.Append(c);
            string tidied = b.ToString().Normalize(NormalizationForm.FormC);
            if (tidied.Length == 0)
            {
                problem = "is empty";
                return null;
            }
            return tidied;
        }

        // Whether text is already tidy: what the published draw file must hold.
        public static bool IsTidy(string s) => Tidy(s, out _) == s;

        static string Problem(string s)
        {
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\t')
                    return "contains a tab";
                if (c == '\n' || c == '\r')
                    return "contains a line break";
                if (char.IsControl(c))
                    return "contains a control character";
                if (char.IsWhiteSpace(c) && c != ' ')
                    return "contains an unusual space character; use ordinary spaces only";
                if (char.GetUnicodeCategory(c) == UnicodeCategory.Format)
                    return "contains an invisible formatting character, such as a zero-width space";
                if (char.IsHighSurrogate(c) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]))
                    i++;
                else if (char.IsSurrogate(c))
                    return "contains an invalid Unicode character";
            }
            return null;
        }

        public static string SortKey(string text)
        {
            // Works on whole characters (runes), not UTF-16 code units, so
            // marks above U+FFFF are recognised and removed too.
            var b = new StringBuilder();
            foreach (Rune r in text.Normalize(NormalizationForm.FormKD).EnumerateRunes())
                if (Rune.GetUnicodeCategory(r) != UnicodeCategory.NonSpacingMark)
                    b.Append(Rune.ToLowerInvariant(r).ToString());
            return b.ToString();
        }

        // Negative if a comes before b, positive if after, 0 if they have
        // the same sort key (which can't happen in a valid list).
        public static int Compare(string a, string b) => CompareCodePoints(SortKey(a), SortKey(b));

        public static IComparer<string> Comparer { get; } = Comparer<string>.Create(Compare);

        // Compares by Unicode code point. (.NET's ordinal comparison compares
        // UTF-16 code units, which differs for characters above U+FFFF.)
        public static int CompareCodePoints(string a, string b)
        {
            var x = a.EnumerateRunes().GetEnumerator();
            var y = b.EnumerateRunes().GetEnumerator();
            while (true)
            {
                bool moreX = x.MoveNext(), moreY = y.MoveNext();
                if (!moreX || !moreY)
                    return moreX ? 1 : moreY ? -1 : 0;
                int c = x.Current.Value.CompareTo(y.Current.Value);
                if (c != 0)
                    return c;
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
    }
}
