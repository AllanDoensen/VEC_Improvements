using System.Text;

namespace VerifiableDraw.Tests;

// Council regions: the input format (groups, then ungrouped candidates), its
// checks, and the two draws. The known answers were worked out without the
// program, from the method as described in the readme.
public class RegionTests
{
    static InputCheck Check(string text) => InputCheck.Run(Encoding.UTF8.GetBytes(text));

    static void OneError(string text, string contains)
    {
        var problem = Assert.Single(Check(text).Errors);
        Assert.Contains(contains, problem.Message);
    }

    // Five groups (four named, in alphabetical order, then one without a
    // name) and three ungrouped candidates, in alphabetical order.
    const string Region = """
        council:
          "Test Region":
            groups:
              - name: "Alpha Party"
                candidates:
                  - name: "ZED, Zoe"
                    party: "Alpha Party"
                  - name: "ABLE, Amy"
                    party: "Alpha Party"
              - name: "Beta Party"
                candidates:
                  - name: "BEE, Bob"
                    party: "Beta Party"
              - name: "Delta Party"
                candidates:
                  - name: "DEE, Dan"
                    party: "Delta Party"
              - name: "Gamma Party"
                candidates:
                  - name: "GEE, Gil"
                    party: "Gamma Party"
              - name:
                candidates:
                  - name: "MOSS, Mia"
                  - name: "KING, Kai"
            ungrouped:
              - name: "ADAMS, Ann"
              - name: "BROWN, Ben"
              - name: "CHAN, Cy"

        """;

    static Seat Seat() => Assert.Single(Check(Region).Seats);

    // ------------------------------------------------------- reading

    [Fact]
    public void A_region_is_read_as_groups_and_ungrouped_candidates()
    {
        var check = Check(Region);
        Assert.Empty(check.Problems);
        var seat = Assert.Single(check.Seats);
        Assert.True(seat.IsRegion);
        Assert.Equal(new[] { "Alpha Party", "Beta Party", "Delta Party", "Gamma Party", null }, seat.Groups.Select(g => g.Name));
        // A group's candidates keep the order the group lodged them in.
        Assert.Equal(new[] { "ZED, Zoe", "ABLE, Amy" }, seat.Groups[0].Candidates.Select(c => c.Name));
        Assert.Equal(new[] { "ADAMS, Ann", "BROWN, Ben", "CHAN, Cy" }, seat.Candidates.Select(c => c.Name));
        Assert.Equal(10, seat.CandidateCount);
    }

    [Fact]
    public void A_region_may_have_only_groups_or_only_ungrouped_candidates()
    {
        Assert.True(Check("council:\n  \"Test Region\":\n    groups:\n      - name:\n        candidates:\n          - name: \"BEE, Bob\"\n").Ok);
        Assert.True(Check("council:\n  \"Test Region\":\n    ungrouped:\n      - name: \"BEE, Bob\"\n").Ok);
    }

    [Fact]
    public void A_region_with_neither_is_an_error() =>
        OneError("council:\n  \"Test Region\":\n    note: \"Empty.\"\n", "has no groups and no ungrouped candidates");

    [Fact]
    public void A_region_listing_candidates_is_an_error() =>
        OneError(Region.Replace("    ungrouped:", "    candidates:"), "lists groups and ungrouped, not candidates");

    [Fact]
    public void A_district_still_lists_candidates()
    {
        var check = Check("assembly:\n  \"Test District\":\n    groups:\n      - name:\n        candidates:\n          - name: \"BEE, Bob\"\n");
        Assert.Contains(check.Errors, e => e.Message.Contains("Unknown key \"groups\""));
    }

    [Fact]
    public void Groups_out_of_order_are_an_error() =>
        OneError(Region.Replace("\"Delta Party\"", "\"Zulu Party\""), "\"Gamma Party\" must come before \"Zulu Party\"");

    [Fact]
    public void A_group_without_a_name_before_a_named_group_is_an_error() =>
        OneError("council:\n  \"Test Region\":\n    groups:\n"
            + "      - name:\n        candidates:\n          - name: \"MOSS, Mia\"\n"
            + "      - name: \"Gamma Party\"\n        candidates:\n          - name: \"GEE, Gil\"\n",
            "\"Gamma Party\" must come before the group without a name led by \"MOSS, Mia\"");

    [Fact]
    public void Groups_without_names_are_ordered_by_their_first_candidate()
    {
        string two(string first, string second) =>
            "council:\n  \"Test Region\":\n    groups:\n"
            + $"      - name:\n        candidates:\n          - name: \"{first}\"\n"
            + $"      - name:\n        candidates:\n          - name: \"{second}\"\n";
        Assert.True(Check(two("ABLE, Amy", "ZED, Zoe")).Ok);
        OneError(two("ZED, Zoe", "ABLE, Amy"), "the group without a name led by \"ABLE, Amy\" must come before");
    }

    // A group without a name is written "name:" with nothing after it. That's
    // the only way: every group has a name line, and ~, null and "" are errors.
    const string NoNameGroup = "council:\n  \"Test Region\":\n    groups:\n      - NAME\n        candidates:\n          - name: \"BEE, Bob\"\n";

    [Fact]
    public void A_group_without_a_name_has_name_with_nothing_after_it()
    {
        var check = Check(NoNameGroup.Replace("NAME", "name:"));
        Assert.Empty(check.Problems);
        Assert.Null(Assert.Single(Assert.Single(check.Seats).Groups).Name);
    }

    [Fact]
    public void A_group_without_a_name_line_is_an_error() =>
        OneError("council:\n  \"Test Region\":\n    groups:\n      - candidates:\n          - name: \"BEE, Bob\"\n",
            "needs a name line. For a group without a name, write name: with nothing after it.");

    [Theory]
    [InlineData("name: ~", "has name: ~")]
    [InlineData("name: null", "has name: null")]
    [InlineData("name: Null", "has name: Null")]
    [InlineData("name: \"\"", "empty name in quotes")]
    [InlineData("name: Alpha Party", "must be in double quotes")]
    public void Other_ways_of_writing_no_name_are_errors(string line, string message)
    {
        var error = Assert.Single(Check(NoNameGroup.Replace("NAME", line)).Errors);
        Assert.Contains(message, error.Message);
    }

    [Fact]
    public void A_group_name_used_twice_is_an_error() =>
        OneError(Region.Replace("\"Beta Party\"\n        candidates", "\"Alpha Party\"\n        candidates"), "is listed twice");

    [Fact]
    public void A_candidate_in_two_groups_is_an_error() =>
        OneError(Region.Replace("\"DEE, Dan\"\n            party: \"Delta Party\"", "\"BEE, Bob\"\n            party: \"Beta Party\""),
            "\"BEE, Bob\" (Beta Party) is listed twice");

    [Fact]
    public void A_candidate_both_grouped_and_ungrouped_is_an_error() =>
        OneError(Region.Replace("\"CHAN, Cy\"", "\"MOSS, Mia\""), "\"MOSS, Mia\" (no party) is listed twice");

    [Fact]
    public void Ungrouped_candidates_out_of_order_are_an_error() =>
        OneError(Region.Replace("\"ADAMS, Ann\"", "\"DAY, Di\""), "aren't in alphabetical order");

    [Fact]
    public void A_group_with_no_candidates_is_an_error() =>
        OneError("council:\n  \"Test Region\":\n    groups:\n      - name: \"Alpha Party\"\n        candidates: []\n", "must list at least one candidate");

    [Fact]
    public void An_unknown_key_in_a_group_is_an_error() =>
        OneError(Region.Replace("      - name: \"Beta Party\"\n", "      - name: \"Beta Party\"\n        letter: \"B\"\n"), "Unknown key \"letter\"");

    // ------------------------------------------------------- the draws

    [Fact]
    public void Each_part_has_its_own_seed()
    {
        // printf 'VerifiableDraw v2\n<test seed>\nCouncil\nTest Region\ngroups' | sha256sum
        Assert.Equal("33d3233d9c5cfd2f97e6fb2dd9d9d3eb05aea1d63f052d182c45222835e34885",
            Convert.ToHexStringLower(Draw.SeatSeed(TestFiles.TestSeedHex, "Council", "Test Region", Draw.GroupsPart)));
        Assert.Equal("78660cd8080c8bf4419f5aa83959f061a643f311454f308de214f464576b68b4",
            Convert.ToHexStringLower(Draw.SeatSeed(TestFiles.TestSeedHex, "Council", "Test Region", Draw.UngroupedPart)));
    }

    [Fact]
    public void The_groups_are_drawn_and_keep_their_candidates_in_order()
    {
        var groups = Draw.GroupOrder(Seat(), TestFiles.TestSeedHex);
        Assert.Equal(new[] { "Gamma Party", null, "Delta Party", "Beta Party", "Alpha Party" }, groups.Select(g => g.Name));
        Assert.Equal(new[] { "MOSS, Mia", "KING, Kai" }, groups[1].Candidates.Select(c => c.Name));
        Assert.Equal(new[] { "ZED, Zoe", "ABLE, Amy" }, groups[4].Candidates.Select(c => c.Name));
    }

    [Fact]
    public void The_ungrouped_candidates_are_drawn_separately()
    {
        Assert.Equal(new[] { "BROWN, Ben", "ADAMS, Ann", "CHAN, Cy" },
            Draw.UngroupedOrder(Seat(), TestFiles.TestSeedHex).Select(c => c.Name));
    }

    [Fact]
    public void A_region_is_not_drawn_as_one_list_of_candidates()
    {
        Assert.Throws<ArgumentException>(() => Draw.BallotOrder(Seat(), TestFiles.TestSeedHex));
    }

    [Theory]
    [InlineData(0, "A")]
    [InlineData(25, "Z")]
    [InlineData(26, "AA")]
    [InlineData(27, "AB")]
    [InlineData(51, "AZ")]
    [InlineData(52, "BA")]
    [InlineData(701, "ZZ")]
    [InlineData(702, "AAA")]
    public void Group_letters_go_A_to_Z_then_AA(int column, string letter) =>
        Assert.Equal(letter, Draw.GroupLetter(column));

    [Fact]
    public void The_output_shows_each_group_with_its_letter_then_the_ungrouped_candidates()
    {
        var check = Check(Region);
        var output = Draw.WriteOutput("in.yaml", check.Sha256, TestFiles.TestSeedHex, "test", check.Seats);
        Assert.Contains("""
              "Test Region":
                groups:
                  seed: "33d3233d9c5cfd2f97e6fb2dd9d9d3eb05aea1d63f052d182c45222835e34885"
                  ballot:
                    - group: "A"
                      name: "Gamma Party"
                      candidates:
                        - name: "GEE, Gil"
                          party: "Gamma Party"
                    - group: "B"
                      name:
                      candidates:
                        - name: "MOSS, Mia"
                        - name: "KING, Kai"
                    - group: "C"
                      name: "Delta Party"
                      candidates:
                        - name: "DEE, Dan"
                          party: "Delta Party"
                    - group: "D"
                      name: "Beta Party"
                      candidates:
                        - name: "BEE, Bob"
                          party: "Beta Party"
                    - group: "E"
                      name: "Alpha Party"
                      candidates:
                        - name: "ZED, Zoe"
                          party: "Alpha Party"
                        - name: "ABLE, Amy"
                          party: "Alpha Party"
                ungrouped:
                  seed: "78660cd8080c8bf4419f5aa83959f061a643f311454f308de214f464576b68b4"
                  ballot:
                    - position: 1
                      name: "BROWN, Ben"
                    - position: 2
                      name: "ADAMS, Ann"
                    - position: 3
                      name: "CHAN, Cy"

            """, output);
    }

    [Fact]
    public void A_part_with_nothing_in_it_is_left_out_of_the_output()
    {
        var check = Check("council:\n  \"Test Region\":\n    groups:\n      - name:\n        candidates:\n          - name: \"BEE, Bob\"\n");
        var output = Draw.WriteOutput("in.yaml", check.Sha256, TestFiles.TestSeedHex, "test", check.Seats);
        Assert.Contains("groups:", output);
        Assert.DoesNotContain("ungrouped:", output);
    }

    // The real 2026 Eastern Victoria Region: 11 groups, including the joint
    // Liberal / The Nationals group and one without a name, and no ungrouped
    // candidates.
    [Fact]
    public void Real_2026_Eastern_Victoria_Region_reads_as_its_groups()
    {
        var seat = InputCheck.Run(File.ReadAllBytes(TestFiles.Candidates(2026))).Seats.Single(s => s.Name == "Eastern Victoria Region");
        Assert.Equal(11, seat.Groups.Count);
        Assert.Empty(seat.Candidates);
        var coalition = seat.Groups.Single(g => g.Name == "Liberal / The Nationals");
        Assert.Equal(new[] { "HEATH, Renee", "BATH, Melina", "GREEN, Matt", "BESANKO, Barry", "CLARK, Richard" },
            coalition.Candidates.Select(c => c.Name));
        var unnamed = seat.Groups.Single(g => g.Name == null);
        Assert.Equal(new[] { "PITT, Ant", "COXALL, Kate" }, unnamed.Candidates.Select(c => c.Name));
    }
}
