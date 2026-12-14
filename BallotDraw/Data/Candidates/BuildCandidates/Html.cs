using System.Net;
using System.Text;
using System.Text.RegularExpressions;

// Just enough HTML reading to get the candidate tables and page headings
// from the VEC's results pages.
public static class Html
{
    // Tags, comments, and the contents of script and style elements.
    static readonly Regex Token = new(
        @"<!--.*?-->|<(script|style)\b[^>]*>.*?</\1\s*>|<(/?)([a-zA-Z][a-zA-Z0-9]*)\b[^>]*>",
        RegexOptions.Singleline | RegexOptions.IgnoreCase);

    // Every table on the page, as a list of rows of cell text. Cell text has
    // its tags removed, entities decoded and white space collapsed.
    public static List<List<List<string>>> Tables(string page)
    {
        var tables = new List<List<List<string>>>();
        List<string>? row = null;
        StringBuilder? cell = null;
        int at = 0;
        foreach (Match m in Token.Matches(page))
        {
            cell?.Append(WebUtility.HtmlDecode(page[at..m.Index]));
            at = m.Index + m.Length;
            if (!m.Groups[3].Success)
                continue; // comment, script or style
            var end = m.Groups[2].Value == "/";
            var tag = m.Groups[3].Value.ToLowerInvariant();
            if (!end && tag == "table")
                tables.Add(new List<List<string>>());
            else if (!end && tag == "tr" && tables.Count > 0)
                row = new List<string>();
            else if (!end && (tag == "td" || tag == "th") && row != null)
                cell = new StringBuilder();
            else if (end && (tag == "td" || tag == "th") && cell != null)
            {
                row!.Add(string.Join(" ", cell.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));
                cell = null;
            }
            else if (end && tag == "tr" && row != null)
            {
                tables[^1].Add(row);
                row = null;
            }
        }
        return tables;
    }

    // Candidate and party from the first table headed "1st pref", in the
    // order the page lists them.
    public static List<(string Name, string Party)> FirstPreferenceRows(string page)
    {
        foreach (var table in Tables(page))
        {
            if (table.Count > 0 && table[0].Any(c => c.Contains("1st pref")))
            {
                var rows = new List<(string, string)>();
                foreach (var r in table.Skip(1))
                {
                    if (r.Count >= 4)
                        rows.Add((r[0], r[1]));
                    else if (r.Count == 3) // some pages leave out the party cell
                        rows.Add((r[0], ""));
                }
                return rows;
            }
        }
        throw new InvalidDataException("no first preference table found");
    }

    // The electorate name: the first h1 or h2 heading that, after removing
    // suffix, ends in "District" or "Region".
    public static string PageTitle(string page, string suffix)
    {
        foreach (Match m in Regex.Matches(page, @"<h([12])[^>]*>(.*?)</h\1>", RegexOptions.Singleline))
        {
            var title = WebUtility.HtmlDecode(Regex.Replace(m.Groups[2].Value, "<[^>]+>", "")).Trim();
            title = Regex.Replace(title, suffix, "", RegexOptions.IgnoreCase).Trim();
            if (title.EndsWith(" District") || title.EndsWith(" Region"))
                return title;
        }
        throw new InvalidDataException("no electorate heading found");
    }

    // The page's visible text, one line per piece of text between tags,
    // with entities decoded and white space collapsed. Empty lines are left out.
    public static List<string> TextLines(string page)
    {
        var lines = new List<string>();
        int at = 0;
        void Add(string text)
        {
            text = Regex.Replace(WebUtility.HtmlDecode(text), @"\s+", " ").Trim();
            if (text != "")
                lines.Add(text);
        }
        foreach (Match m in Token.Matches(page))
        {
            Add(page[at..m.Index]);
            at = m.Index + m.Length;
        }
        Add(page[at..]);
        return lines;
    }
}
