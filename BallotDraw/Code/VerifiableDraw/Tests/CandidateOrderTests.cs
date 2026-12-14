namespace VerifiableDraw.Tests;

public class CandidateOrderTests
{
    static Candidate C(string name, string? party = null) => new(name, party!);

    [Theory]
    [InlineData("McLEAN, Laura", "mclean, laura")]
    [InlineData("DOLEJŠÍ, Jan", "dolejsi, jan")]
    [InlineData("O'BRIEN, Pat", "o'brien, pat")]
    [InlineData("ÆSOP", "æsop")]
    public void Sort_key_ignores_case_and_accents(string name, string expected)
    {
        Assert.Equal(expected, CandidateOrder.SortKey(name));
    }

    [Fact]
    public void Sort_key_handles_characters_above_U_FFFF()
    {
        // U+1D167 is a combining mark (category Mn) above U+FFFF, stored in
        // UTF-16 as two code units. It must be removed like any other mark.
        Assert.Equal("ab", CandidateOrder.SortKey("A\U0001D167B"));
        // U+10400 (Deseret capital long I) lowercases to U+10428.
        Assert.Equal("\U00010428", CandidateOrder.SortKey("\U00010400"));
    }

    [Fact]
    public void Names_sort_alphabetically_whatever_their_case_or_accents()
    {
        var names = new[] { "MORRIS, Ann", "de BONO, Carl", "DOLEJŠÍ, Jan", "McLEAN, Laura", "DOLAN, Sue", "ZED" };
        var sorted = names.Select(n => C(n)).Order(CandidateOrder.Comparer).Select(c => c.Name);
        Assert.Equal(new[] { "de BONO, Carl", "DOLAN, Sue", "DOLEJŠÍ, Jan", "McLEAN, Laura", "MORRIS, Ann", "ZED" }, sorted);
    }

    [Fact]
    public void Names_with_the_same_sort_key_are_ordered_as_written()
    {
        // "SMITH, Jo" and "Smith, Jo" have the same sort key, so the names
        // as written decide. They first differ at the second letter, and
        // "M" (U+004D) comes before "m" (U+006D).
        Assert.True(CandidateOrder.Compare(C("SMITH, Jo"), C("Smith, Jo")) < 0);
        Assert.True(CandidateOrder.Compare(C("SMITH, Jo"), C("SMITH, Jó")) < 0);
    }

    [Fact]
    public void The_same_name_is_ordered_by_party_with_no_party_first()
    {
        Assert.True(CandidateOrder.Compare(C("SMITH, Jo"), C("SMITH, Jo", "Alpha")) < 0);
        Assert.True(CandidateOrder.Compare(C("SMITH, Jo", "alpha"), C("SMITH, Jo", "Beta")) < 0);
        Assert.True(CandidateOrder.Compare(C("SMITH, Jo", "Alpha"), C("SMITH, Jo", "alpha")) < 0);
    }

    [Fact]
    public void The_same_candidate_compares_equal()
    {
        Assert.Equal(0, CandidateOrder.Compare(C("SMITH, Jo", "Alpha"), C("SMITH, Jo", "Alpha")));
        Assert.Equal(0, CandidateOrder.Compare(C("SMITH, Jo"), C("SMITH, Jo")));
    }

    [Fact]
    public void Text_is_compared_by_code_point_not_utf16_unit()
    {
        // U+1F600 is stored in UTF-16 as D83D DE00, which an ordinal (UTF-16)
        // comparison would put before U+FF21. By code point, it comes after.
        Assert.True(CandidateOrder.CompareCodePoints("Ａ", "\U0001F600") < 0);
        Assert.True(string.CompareOrdinal("Ａ", "\U0001F600") > 0);
        Assert.True(CandidateOrder.CompareCodePoints("ab", "abc") < 0);
        Assert.Equal(0, CandidateOrder.CompareCodePoints("abc", "abc"));
    }

    [Theory]
    [InlineData(2018)]
    [InlineData(2022)]
    [InlineData(2026)]
    public void The_candidate_files_are_in_this_order(int year)
    {
        var check = InputCheck.Run(File.ReadAllBytes(TestFiles.Candidates(year)));
        Assert.Empty(check.Problems);
        foreach (var seat in check.Seats)
            Assert.Equal(seat.Candidates.Order(CandidateOrder.Comparer), seat.Candidates);
    }
}
