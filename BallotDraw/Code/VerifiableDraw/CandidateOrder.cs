using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace VerifiableDraw
{
    // The alphabetical order that candidates must be listed in, within each
    // seat, in an input file. It's part of the method: every implementation
    // must order candidates exactly like this.
    //
    // Two candidates are compared by, in turn:
    //   1. the sort key of their names (below)
    //   2. their names exactly as written
    //   3. the sort key of their parties (no party counts as "")
    //   4. their parties exactly as written
    // Each comparison is by Unicode code point, first difference wins.
    //
    // The sort key of a text is made by decomposing it (Unicode NFKD),
    // removing every non-spacing mark (Unicode general category Mn), and
    // lowercasing every character (Unicode simple lowercase mapping). So
    // case and accents don't matter: "McLEAN" sorts as "mclean", "DOLEJŠÍ"
    // as "dolejsi", and "de BONO" comes before "DOLAN".
    public static class CandidateOrder
    {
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

        // Negative if a comes before b, positive if after, 0 if they're the
        // same candidate (same name and same party).
        public static int Compare(Candidate a, Candidate b)
        {
            int c = CompareCodePoints(SortKey(a.Name), SortKey(b.Name));
            if (c == 0) c = CompareCodePoints(a.Name, b.Name);
            if (c == 0) c = CompareCodePoints(SortKey(a.Party ?? ""), SortKey(b.Party ?? ""));
            if (c == 0) c = CompareCodePoints(a.Party ?? "", b.Party ?? "");
            return c;
        }

        public static IComparer<Candidate> Comparer { get; } = Comparer<Candidate>.Create(Compare);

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
    }

    // The order that a region's groups must be listed in, in an input file.
    // Like CandidateOrder, it's part of the method, because the draw shuffles
    // the groups as listed.
    //
    // Groups with a name come first, ordered by the sort key of their names,
    // then the names exactly as written (as in CandidateOrder). Then groups
    // without a name, ordered by their first candidate, in CandidateOrder.
    public static class GroupOrder
    {
        public static int Compare(Group a, Group b)
        {
            if (a.Name != null && b.Name != null)
            {
                int c = CandidateOrder.CompareCodePoints(CandidateOrder.SortKey(a.Name), CandidateOrder.SortKey(b.Name));
                return c != 0 ? c : CandidateOrder.CompareCodePoints(a.Name, b.Name);
            }
            if (a.Name != null || b.Name != null)
                return a.Name != null ? -1 : 1;
            return CandidateOrder.Compare(a.Candidates[0], b.Candidates[0]);
        }

        public static IComparer<Group> Comparer { get; } = Comparer<Group>.Create(Compare);

        public static string Describe(Group g) =>
            g.Name != null ? $"\"{g.Name}\"" : $"the group without a name led by \"{g.Candidates[0].Name}\"";
    }
}
