namespace BuildCandidates.Tests;

public class HtmlTests
{
    [Fact]
    public void Reads_every_table_as_rows_of_cell_text()
    {
        var tables = Html.Tables("""
            <table><tr><th>A</th><th>B</th></tr><tr><td>1</td><td>2</td></tr></table>
            <p>between</p>
            <TABLE><TR><TD>x</TD></TR></TABLE>
            """);
        Assert.Equal(2, tables.Count);
        Assert.Equal(new[] { "A", "B" }, tables[0][0]);
        Assert.Equal(new[] { "1", "2" }, tables[0][1]);
        Assert.Equal(new[] { "x" }, tables[1][0]);
    }

    [Fact]
    public void Cell_text_drops_tags_decodes_entities_and_tidies_spaces()
    {
        var tables = Html.Tables(
            "<table><tr><td>\n  <span>SMITH,</span>&nbsp;John \n</td><td>Labor &amp; Co</td></tr></table>");
        Assert.Equal(new[] { "SMITH, John", "Labor & Co" }, tables[0][0]);
    }

    [Fact]
    public void Ignores_comments_scripts_and_styles()
    {
        var tables = Html.Tables("""
            <!-- <table><tr><td>comment</td></tr></table> -->
            <script>var s = "<table><tr><td>script</td></tr></table>";</script>
            <style>td { color: red; }</style>
            <table><tr><td>real</td></tr></table>
            """);
        var table = Assert.Single(tables);
        Assert.Equal(new[] { "real" }, table[0]);
    }

    [Fact]
    public void Finds_candidates_in_the_first_preference_table()
    {
        var page = """
            <table><tr><th>Turnout</th></tr><tr><td>1</td><td>2</td><td>3</td><td>4</td></tr></table>
            <table>
              <tr><th>Candidate</th><th>Party</th><th>1st pref votes</th><th>%</th></tr>
              <tr><td>SMITH, John</td><td>LABOR</td><td>100</td><td>50.0</td></tr>
              <tr><td>BROWN, Jane</td><td>100</td><td>50.0</td></tr>
              <tr><td>Total</td></tr>
            </table>
            """;
        Assert.Equal(new[] { ("SMITH, John", "LABOR"), ("BROWN, Jane", "") }, Html.FirstPreferenceRows(page));
    }

    [Fact]
    public void A_page_with_no_first_preference_table_is_an_error()
    {
        Assert.Throws<InvalidDataException>(() => Html.FirstPreferenceRows("<table><tr><th>Other</th></tr></table>"));
    }

    [Theory]
    [InlineData("<h1>Victorian Electoral Commission</h1><h2>Albert Park District</h2>", @"\s*$", "Albert Park District")]
    [InlineData("<h1>Northern Victoria <b>Region</b> results</h1>", @"\s*(supplementary election )?results$", "Northern Victoria Region")]
    [InlineData("<h1>Narracan District supplementary election results</h1>", @"\s*(supplementary election )?results$", "Narracan District")]
    [InlineData("<h2>Mount Waverley District &amp; more</h2><h2>Box Hill District</h2>", @"\s*$", "Box Hill District")]
    public void Page_title_is_the_electorate_name(string page, string suffix, string expected)
    {
        Assert.Equal(expected, Html.PageTitle(page, suffix));
    }

    [Fact]
    public void A_page_with_no_electorate_heading_is_an_error()
    {
        Assert.Throws<InvalidDataException>(() => Html.PageTitle("<h1>Results</h1>", @"\s*$"));
    }
}
