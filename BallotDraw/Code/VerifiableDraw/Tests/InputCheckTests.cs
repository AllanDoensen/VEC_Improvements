using System.Text;

namespace VerifiableDraw.Tests;

public class InputCheckTests
{
    static InputCheck Check(string text) => InputCheck.Run(Encoding.UTF8.GetBytes(text));

    // Asserts the check found exactly one error, containing the given text, on the given line.
    static void OneError(string text, long line, string contains)
    {
        var problem = Assert.Single(Check(text).Errors);
        Assert.Contains(contains, problem.Message);
        Assert.Equal(line, problem.Line);
    }

    const string Good = """
        year: 2026
        source: "Test"
        assembly:
          "Zeta District":
            note: "A note."
            candidates:
              - name: "ABLE, Amy"
              - name: "ZED, Zoe"
                party: "Party Z"
        council:
          "Beta Region":
            groups:
              - name:
                candidates:
                  - name: "BEE, Bob"
                    party: "Party B"

        """;

    [Fact]
    public void A_good_file_has_no_problems()
    {
        var check = Check(Good);
        Assert.Empty(check.Problems);
        Assert.True(check.Ok);
        Assert.Equal(new[] { "Zeta District", "Beta Region" }, check.Seats.Select(s => s.Name));
        Assert.Equal(new[] { "Assembly", "Council" }, check.Seats.Select(s => s.House));
        Assert.Equal(new Candidate("ABLE, Amy", null!), check.Seats[0].Candidates[0]);
        Assert.Equal(new Candidate("ZED, Zoe", "Party Z"), check.Seats[0].Candidates[1]);
    }

    [Fact]
    public void Sha256_is_of_the_exact_bytes()
    {
        var bytes = Encoding.UTF8.GetBytes(Good);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)), InputCheck.Run(bytes).Sha256);
    }

    [Fact]
    public void A_file_may_have_only_one_house()
    {
        var check = Check("council:\n  \"Beta Region\":\n    ungrouped:\n      - name: \"BEE, Bob\"\n");
        Assert.True(check.Ok);
        Assert.Equal("Council", Assert.Single(check.Seats).House);
    }

    // ------------------------------------------------- the file itself

    [Fact]
    public void An_empty_file_is_an_error() => OneError("", 1, "empty");

    [Fact]
    public void Invalid_utf8_is_an_error()
    {
        var problem = Assert.Single(InputCheck.Run(new byte[] { 0x61, 0xff, 0x62 }).Errors);
        Assert.Contains("UTF-8", problem.Message);
    }

    [Fact]
    public void A_byte_order_mark_is_an_error() => OneError("﻿" + Good, 1, "byte order mark");

    [Fact]
    public void Windows_line_endings_are_an_error() => OneError(Good.Replace("\n", "\r\n"), 1, "line endings");

    [Fact]
    public void Broken_yaml_is_an_error() => OneError("assembly:\n  \"A District\":\n    candidates: [\n", 4, "isn't valid YAML");

    [Fact]
    public void A_duplicate_seat_is_an_error()
    {
        var problem = Assert.Single(Check("assembly:\n  \"A District\":\n    candidates:\n      - name: \"X\"\n  \"A District\":\n    candidates:\n      - name: \"Y\"\n").Errors);
        Assert.Contains("Duplicate key", problem.Message);
    }

    [Fact]
    public void More_than_one_document_is_an_error() =>
        OneError("assembly:\n  \"A District\":\n    candidates:\n      - name: \"X\"\n---\nyear: 2026\n", 6, "one YAML document");

    [Fact]
    public void Anchors_and_aliases_are_errors()
    {
        var errors = Check("assembly:\n  \"A District\":\n    candidates:\n      - name: &n \"X\"\n      - name: *n\n").Errors.ToList();
        Assert.Contains(errors, e => e.Message.Contains("anchors and aliases"));
    }

    [Fact]
    public void Tags_are_errors()
    {
        var errors = Check("assembly:\n  \"A District\":\n    candidates:\n      - name: !!str \"X\"\n").Errors.ToList();
        Assert.Contains(errors, e => e.Message.Contains("tags"));
    }

    // ------------------------------------------------------------- keys

    [Theory]
    [InlineData("asembly", "Unknown key \"asembly\"")]
    [InlineData("Assembly", "Unknown key \"Assembly\"")]
    public void A_misspelt_house_is_an_error(string key, string message)
    {
        var errors = Check(Good.Replace("assembly:", key + ":")).Errors.ToList();
        Assert.Contains(errors, e => e.Message.Contains(message) && e.Line == 3);
    }

    [Fact]
    public void No_seats_at_all_is_an_error()
    {
        var errors = Check("year: 2026\n").Errors.ToList();
        Assert.Contains(errors, e => e.Message.Contains("no seats"));
    }

    [Fact]
    public void A_misspelt_seat_key_is_an_error()
    {
        var errors = Check(Good.Replace("candidates:\n      - name: \"ABLE", "candidtes:\n      - name: \"ABLE")).Errors.ToList();
        Assert.Contains(errors, e => e.Message.Contains("Unknown key \"candidtes\""));
        Assert.Contains(errors, e => e.Message.Contains("has no candidates list"));
    }

    [Fact]
    public void A_misspelt_candidate_key_is_an_error()
    {
        var errors = Check(Good.Replace("party: \"Party Z\"", "pary: \"Party Z\"")).Errors.ToList();
        Assert.Contains(errors, e => e.Message.Contains("Unknown key \"pary\"") && e.Line == 9);
    }

    [Fact]
    public void A_candidate_with_no_name_is_an_error() =>
        OneError("assembly:\n  \"A District\":\n    candidates:\n      - party: \"P\"\n", 4, "has no name");

    [Fact]
    public void A_quoted_key_is_an_error() => OneError(Good.Replace("year:", "\"year\":"), 1, "without quotes");

    // ----------------------------------------------------------- values

    [Theory]
    [InlineData("party: ~")]
    [InlineData("party: null")]
    [InlineData("party:")]
    [InlineData("party: Party Z")]
    [InlineData("party: 'Party Z'")]
    public void A_value_not_in_double_quotes_is_an_error(string party) =>
        OneError(Good.Replace("party: \"Party Z\"", party), 9, "double quotes");

    [Theory]
    [InlineData("\"\"", "is empty")]
    [InlineData("\" ZED, Zoe\"", "starts or ends with a space")] // also out of order, see below
    [InlineData("\"ZED, Zoe \"", "starts or ends with a space")]
    [InlineData("\"ZED,  Zoe\"", "two spaces in a row")]
    [InlineData("\"ZED,\\tZoe\"", "control character")]
    [InlineData("\"ZED,\\u00a0Zoe\"", "unusual space")]
    [InlineData("\"ZE\\u0301D, Zoe\"", "NFC")]
    [InlineData("\"ZED, Zoe\\ud800\"", "invalid Unicode")]
    public void Untidy_text_is_an_error(string name, string message)
    {
        // An empty name, or one starting with a space, also sorts before
        // "ABLE, Amy", so those get an order error too.
        var errors = Check(Good.Replace("\"ZED, Zoe\"", name)).Errors.ToList();
        var problem = Assert.Single(errors, e => !e.Message.Contains("alphabetical order"));
        Assert.Contains(message, problem.Message);
        Assert.Equal(8, problem.Line);
    }

    [Theory]
    [InlineData("year: \"2026\"")]
    [InlineData("year: 26")]
    [InlineData("year: twenty")]
    public void A_bad_year_is_an_error(string year) => OneError(Good.Replace("year: 2026", year), 1, "four-digit year");

    [Fact]
    public void A_district_under_council_is_an_error() =>
        OneError(Good.Replace("\"Beta Region\"", "\"Beta District\""), 11, "must end in \"Region\"");

    [Fact]
    public void A_region_under_assembly_is_an_error() =>
        OneError(Good.Replace("\"Zeta District\"", "\"Zeta Region\""), 4, "must end in \"District\"");

    [Fact]
    public void A_seat_named_only_district_is_an_error() =>
        OneError(Good.Replace("\"Zeta District\"", "\"District\""), 4, "must end in \"District\"");

    [Fact]
    public void An_empty_candidates_list_is_an_error() =>
        OneError("assembly:\n  \"A District\":\n    candidates: []\n", 3, "at least one candidate");

    [Fact]
    public void An_empty_house_is_an_error() => OneError("assembly: {}\n", 1, "at least one seat");

    // ------------------------------------------------------------ order

    [Fact]
    public void Candidates_out_of_order_are_an_error()
    {
        var text = Good.Replace("- name: \"ABLE, Amy\"", "- name: \"ZZZ, Amy\"");
        OneError(text, 8, "\"ZED, Zoe\" must come before \"ZZZ, Amy\"");
    }

    [Fact]
    public void Case_and_accents_do_not_affect_order()
    {
        var check = Check("assembly:\n  \"A District\":\n    candidates:\n      - name: \"de BONO, Carl\"\n      - name: \"DOLEJŠÍ, Jan\"\n      - name: \"McLEAN, Laura\"\n");
        Assert.Empty(check.Problems);
    }

    [Fact]
    public void The_same_candidate_twice_is_an_error() =>
        OneError("assembly:\n  \"A District\":\n    candidates:\n      - name: \"X\"\n        party: \"P\"\n      - name: \"X\"\n        party: \"P\"\n", 6, "listed twice");

    [Fact]
    public void The_same_name_with_different_parties_is_allowed_with_a_note()
    {
        var check = Check("assembly:\n  \"A District\":\n    candidates:\n      - name: \"X\"\n      - name: \"X\"\n        party: \"P\"\n");
        Assert.True(check.Ok);
        var note = Assert.Single(check.Notes);
        Assert.Contains("appears 2 times", note.Message);
        Assert.Equal(4, note.Line);
    }

    [Fact]
    public void The_same_name_with_parties_in_the_wrong_order_is_an_error() =>
        OneError("assembly:\n  \"A District\":\n    candidates:\n      - name: \"X\"\n        party: \"Q\"\n      - name: \"X\"\n        party: \"P\"\n", 6, "alphabetical order");

    // ------------------------------------------------------- reporting

    [Fact]
    public void Every_problem_is_reported_in_line_order()
    {
        var check = Check("assembly:\n  \"A District\":\n    candidates:\n      - name: \"ZED\"\n      - name: \"ABLE \"\n        pary: \"P\"\n");
        Assert.Equal(3, check.Errors.Count());
        Assert.Equal(check.Problems.OrderBy(p => p.Line).ThenBy(p => p.Column), check.Problems);
    }
}
