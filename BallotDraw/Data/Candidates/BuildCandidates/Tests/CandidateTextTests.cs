namespace BuildCandidates.Tests;

public class CandidateTextTests
{
    // ------------------------------------------------- matching names

    [Theory]
    [InlineData("SIRNINGER RANKIN, Nadia", "Nadia Sirninger Rankin")]
    [InlineData("SMITH, John", "John  Smith")]
    [InlineData("McLEAN, Laura", "Laura McLean")]
    public void Same_name_is_an_exact_match(string listed, string full)
    {
        Assert.Equal("exact", CandidateText.SamePerson(listed, full));
    }

    // Real cases from the VEC's 2022 spreadsheet, which has a few
    // cut-short or misspelt surnames.
    [Theory]
    [InlineData("McLEAN, Laura", "Laura Mclea")]
    [InlineData("CHRISTOE, Ian", "Ian Christo")]
    public void Cut_short_surname_is_a_close_match(string listed, string full)
    {
        Assert.Equal("close", CandidateText.SamePerson(listed, full));
    }

    [Theory]
    [InlineData("SMITH, John", "Jane Brown")]
    [InlineData("SMITH, John", "Jane Smithers")]
    [InlineData("SMITH, John", "John Brown")]
    public void Different_person_is_no_match(string listed, string full)
    {
        Assert.Null(CandidateText.SamePerson(listed, full));
    }

    // -------------------------------------------------------------- CSV

    [Theory]
    [InlineData("Albert Park District", "Albert Park District")]
    [InlineData("", "")]
    [InlineData("SMITH, John", "\"SMITH, John\"")]
    [InlineData("The \"Best\" Party", "\"The \"\"Best\"\" Party\"")]
    [InlineData("two\nlines", "\"two\nlines\"")]
    public void Csv_fields_are_quoted_only_when_needed(string given, string expected)
    {
        Assert.Equal(expected, CandidateText.CsvField(given));
    }

    // ------------------------------------------------------------- YAML

    [Theory]
    [InlineData("SMITH, John", "\"SMITH, John\"")]
    [InlineData("NO", "\"NO\"")]
    [InlineData("a\"b", "\"a\\\"b\"")]
    [InlineData("a\\b", "\"a\\\\b\"")]
    [InlineData("a\nb", "\"a\\nb\"")]
    [InlineData("a\tb", "\"a\\tb\"")]
    [InlineData("a\u0001b", "\"a\\u0001b\"")]
    [InlineData("DOLEJŠÍ", "\"DOLEJŠÍ\"")]
    public void Yaml_values_are_quoted_and_escaped(string given, string expected)
    {
        Assert.Equal(expected, CandidateText.YamlQuote(given));
    }
}
