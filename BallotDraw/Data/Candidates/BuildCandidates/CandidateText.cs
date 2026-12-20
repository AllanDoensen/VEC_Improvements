using System.Text;

// Text rules for the candidate lists: matching names, reading and writing
// CSV, the order of the lists, and writing draw requests. Kept apart from
// Program.cs so they can be tested.
public static class CandidateText
{
    // A candidate in the lists: no party is null, not "".
    public record Person(string Name, string? Party);

    // A group in a region: the name above its column (null if none), and its
    // candidates in the order the group lodged them.
    public record ListedGroup(string? Name, List<Person> Candidates);

    // The order of candidates in the lists. Two candidates are compared by,
    // in turn: the sort key of their names (the draw program's
    // TextRules.SortKey: case and accents don't count), their names exactly as
    // written, the sort key of their parties (no party counts as ""), and
    // their parties exactly as written. Each comparison is by Unicode code
    // point, and the first difference decides.
    public static int ComparePeople(Person a, Person b)
    {
        int c = VerifiableDraw.TextRules.Compare(a.Name, b.Name);
        if (c == 0) c = VerifiableDraw.TextRules.CompareCodePoints(a.Name, b.Name);
        if (c == 0) c = VerifiableDraw.TextRules.Compare(a.Party ?? "", b.Party ?? "");
        if (c == 0) c = VerifiableDraw.TextRules.CompareCodePoints(a.Party ?? "", b.Party ?? "");
        return c;
    }

    public static IComparer<Person> PersonOrder { get; } = Comparer<Person>.Create(ComparePeople);

    // The order of a region's groups in the lists: groups with a name first,
    // by the sort key of their names, then their names exactly as written;
    // then groups without a name, by their first candidate (PersonOrder).
    public static int CompareGroups(ListedGroup a, ListedGroup b)
    {
        if (a.Name != null && b.Name != null)
        {
            int c = VerifiableDraw.TextRules.Compare(a.Name, b.Name);
            return c != 0 ? c : VerifiableDraw.TextRules.CompareCodePoints(a.Name, b.Name);
        }
        if (a.Name != null || b.Name != null)
            return a.Name != null ? -1 : 1;
        return ComparePeople(a.Candidates[0], b.Candidates[0]);
    }

    public static IComparer<ListedGroup> GroupOrder { get; } = Comparer<ListedGroup>.Create(CompareGroups);

    // listed is "SIRNINGER RANKIN, Nadia"; full is "Nadia Sirninger Rankin".
    // Returns "exact", "close" (first name matches and the surnames start the
    // same: the spreadsheet has a few cut-short or misspelt surnames) or null.
    public static string? SamePerson(string listed, string full)
    {
        var parts = listed.Split(',', 2);
        var surname = parts[0].Trim().ToLowerInvariant();
        var given = parts[1].Trim().ToLowerInvariant();
        var fullWords = Words(full.ToLowerInvariant());
        if (string.Join(" ", fullWords).EndsWith(surname))
            return "exact";
        var surnameWords = Words(surname);
        if (fullWords[0] == Words(given)[0] && Prefix(fullWords[^1], 4) == Prefix(surnameWords[^1], 4))
            return "close";
        return null;
    }

    // Quotes a CSV field only when it holds a comma, quote or line break.
    public static string CsvField(string s) =>
        s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

    // Reads CSV text as written by CsvField: fields separated by commas,
    // quoted when they hold a comma, quote or line break, rows ending in
    // "\r\n" or "\n".
    public static List<List<string>> ReadCsv(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        bool quoted = false, any = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else field.Append(c);
                continue;
            }
            switch (c)
            {
                case '"': quoted = true; any = true; break;
                case ',': row.Add(field.ToString()); field.Clear(); any = true; break;
                case '\r': break;
                case '\n': row.Add(field.ToString()); field.Clear(); rows.Add(row); row = new(); any = false; break;
                default: field.Append(c); any = true; break;
            }
        }
        if (quoted)
            throw new InvalidDataException("CSV: a quoted field isn't closed.");
        if (any)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }
        return rows;
    }

    // A candidate as an entry in a draw request, as the style guide suggests:
    // "SURNAME, Given names (Party)", or the name alone with no party.
    public static string Entry(Person p) => p.Party == null ? p.Name : $"{p.Name} ({p.Party})";

    // A group as an entry in a region's groups draw: its name, or for a group
    // without a name, "Unnamed group" and its candidates' names in the order
    // the group lodged them.
    public static string Entry(ListedGroup g) =>
        g.Name ?? $"Unnamed group ({string.Join("; ", g.Candidates.Select(c => c.Name))})";

    // A value in a draw request: written as it is when the draw program reads
    // it back unchanged (it starts with a letter or digit, and holds nothing
    // YAML gives a meaning to), otherwise in double quotes.
    public static string RequestValue(string s)
    {
        bool plain = s.Length > 0 && char.IsLetterOrDigit(s, 0)
            && !s.Contains(": ") && !s.Contains(" #") && !s.EndsWith(':');
        return plain ? s : VerifiableDraw.TextRules.Q(s);
    }

    static string[] Words(string s) => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    static string Prefix(string s, int n) => s.Length <= n ? s : s[..n];
}
