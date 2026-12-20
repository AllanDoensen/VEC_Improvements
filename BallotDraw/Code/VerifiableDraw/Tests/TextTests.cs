namespace VerifiableDraw.Tests;

// Tests for TextRules: tidying, the sort key and the order of text.
public class TextTests
{
    [Theory]
    [InlineData("SMITH, Jane", "SMITH, Jane")]
    [InlineData("  SMITH,   Jane  ", "SMITH, Jane")]
    [InlineData("Unnamed group (A;  B)", "Unnamed group (A; B)")]
    [InlineData("DOLEJS\u030C\u0301I", "DOLEJŠ\u0301I")]   // a letter plus a separate accent becomes one letter
    [InlineData("Ame\u0301lie", "Amélie")]
    public void Text_is_tidied(string given, string expected)
    {
        Assert.Equal(expected.Normalize(System.Text.NormalizationForm.FormC), TextRules.Tidy(given, out string problem));
        Assert.Null(problem);
    }

    [Theory]
    [InlineData("", "is empty")]
    [InlineData("   ", "is empty")]
    [InlineData("A\tB", "contains a tab")]
    [InlineData("A\nB", "contains a line break")]
    [InlineData("A\u0001B", "contains a control character")]
    [InlineData("A\u00a0B", "unusual space character")]
    [InlineData("A\u200bB", "invisible formatting character")]
    public void Bad_text_is_an_error_not_tidied(string given, string message)
    {
        Assert.Null(TextRules.Tidy(given, out string problem));
        Assert.Contains(message, problem);
    }

    [Fact]
    public void A_broken_UTF16_character_is_an_error()
    {
        Assert.Null(TextRules.Tidy("A" + (char)0xD800 + "B", out string problem));
        Assert.Contains("invalid Unicode character", problem);
    }

    [Theory]
    [InlineData("SMITH, Jane", true)]
    [InlineData("SMITH,  Jane", false)]
    [InlineData(" SMITH", false)]
    [InlineData("Ame\u0301lie", false)]
    public void Only_tidy_text_is_tidy(string text, bool tidy) => Assert.Equal(tidy, TextRules.IsTidy(text));

    [Theory]
    [InlineData("McLEAN", "mclean")]
    [InlineData("DOLEJŠÍ", "dolejsi")]
    [InlineData("Ame\u0301lie", "amelie")]
    [InlineData("\ufb01ELD", "field")]          // the "ﬁ" ligature
    [InlineData("O'BRIEN", "o'brien")]
    public void Sort_key_ignores_case_and_accents(string text, string key) => Assert.Equal(key, TextRules.SortKey(text));

    // The examples in guide 04, section 5.1.
    [Theory]
    [InlineData("de BONO", "DOLAN")]
    [InlineData("DOLEJŠÍ", "DOLEJSKY")]
    [InlineData("SMITH, John", "SMITHERS, Ann")]
    [InlineData("O'BRIEN, John", "OAKES, Ann")]
    [InlineData("SMITH, John", "SMITH, John (Liberal)")]
    [InlineData("Liberal", "Liberal / The Nationals")]
    [InlineData("Ärzte", "BAKER")]           // Ä sorts as a
    public void Order_is_by_sort_key(string first, string second)
    {
        Assert.True(TextRules.Compare(first, second) < 0, $"{first} should come before {second}");
        Assert.True(TextRules.Compare(second, first) > 0);
    }

    [Fact]
    public void Text_that_differs_only_in_case_or_accents_has_the_same_sort_key()
    {
        Assert.Equal(0, TextRules.Compare("SMITH, John", "Smith, John"));
        Assert.Equal(0, TextRules.Compare("DOLEJŠÍ", "DOLEJSI"));
    }

    [Fact]
    public void The_en_dash_comes_after_the_basic_latin_letters()
    {
        Assert.True(TextRules.Compare("A z", "A \u2013") < 0);
    }

    [Fact]
    public void Code_points_above_FFFF_are_compared_as_whole_characters()
    {
        // U+1F600 is above U+FFFF; in UTF-16 it starts with D83D, below U+FFFD.
        Assert.True(TextRules.CompareCodePoints("\ufffd", "\U0001F600") < 0);
        Assert.True(string.CompareOrdinal("\ufffd", "\U0001F600") > 0);
    }

    [Theory]
    [InlineData("plain", "\"plain\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData("back\\slash", "\"back\\\\slash\"")]
    [InlineData("O'BRIEN – Ärzte", "\"O'BRIEN – Ärzte\"")]
    public void Text_is_quoted_for_yaml(string given, string expected) => Assert.Equal(expected, TextRules.Q(given));
}
