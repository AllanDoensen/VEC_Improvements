using System.Text;

// Text rules for the candidate lists: matching names, and writing CSV and
// YAML values. Sorting uses the draw program's CandidateOrder. Kept apart
// from Program.cs so they can be tested.
public static class CandidateText
{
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

    // A YAML string in double quotes. Quoting every string stops YAML reading
    // values like "NO" or "1e3" as anything but text.
    public static string YamlQuote(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (var c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                default:
                    if (c < 0x20) sb.Append($"\\u{(int)c:x4}");
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }

    static string[] Words(string s) => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);

    static string Prefix(string s, int n) => s.Length <= n ? s : s[..n];
}
