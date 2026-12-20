using System.Text;
using System.Text.RegularExpressions;

namespace VerifiableDraw.Tests;

// Tests for verify: a real draw result must verify against its published
// draw file without any website, and any change to either must not. They
// use the Nepean example, drawn from the real seed sources, and results
// drawn from the saved pulses, headers, rounds and blocks.
public class VerifyTests
{
    static readonly Lazy<(string Published, string Result)> AllFour = new(() =>
    {
        var (published, result, _) = SharedSeedTests.PublishAndDraw(SharedSeedTests.AllSources);
        return (published, result);
    });

    static string Read(string ending) => File.ReadAllText(TestFiles.Nepean(ending));

    // NIST's certificate is checked against the chain in the evidence, so
    // these tests need no network and no trusted certificate authorities.
    static VerifyReport Check(string published, string result) =>
        Verify.Run(Encoding.UTF8.GetBytes(published), Encoding.UTF8.GetBytes(result));

    static void Verified(VerifyReport r) => Assert.True(r.Verified, r.Failure);

    static void NotVerified(VerifyReport r, string message)
    {
        Assert.False(r.Verified);
        Assert.Contains(message, r.Failure);
    }

    // ---------------------------------------------------- good results

    [Fact]
    public void The_Nepean_example_verifies()
    {
        var r = Check(Read(".draw.yaml"), Read(".result.yaml"));
        Verified(r);
        Assert.Equal(TestFiles.ExampleVersion, r.ResultVersion);
        Assert.Contains(r.Checked, c => c.StartsWith("Published draw file: fingerprint f2d84a32"));
        Assert.Contains(r.Checked, c => c.StartsWith("Seed: nist at 2026-04-10T13:00:00+10:00: used, f658ffc9"));
        Assert.Contains(r.Checked, c => c.StartsWith("Seed: bitcoin block 944417: used, 00000000000000000001867"));
        Assert.Contains(r.Checked, c => c.StartsWith("Seed: drand at 2026-04-10T13:00:00+10:00: used, 68975517"));
        Assert.Contains(r.Checked, c => c.StartsWith("Seed: ethereum at 2026-04-10T13:00:00+10:00: used, 5dcece5d"));
        Assert.Contains(r.Checked, c => c.StartsWith("Seed: 4699b123c69407847590700791c1ff886de938872d15594164ed5aafae781dd4"));
        Assert.Contains(r.Checked, c => c.StartsWith("Draws: drew 1 draw again."));
        Assert.Contains(r.NotChecked, c => c.Contains("still in Bitcoin's main chain"));
        Assert.Contains(r.NotChecked, c => c.Contains("was finalized"));
        Assert.Contains(r.NotChecked, c => c.Contains("that NIST's certificate authority was trusted when the draw was run")
            && c.Contains("\"DigiCert Global Root G2\" (SHA-256 fingerprint cb3ccbb76031e5e0138f8dd39a23f9de47ffc35e43c1144cea27d46a5ab1cb5f)"));
    }

    // NIST's certificate is checked against the chain in the evidence, not
    // this computer's certificate authorities: a chain missing its root, or
    // with another certificate in it, is caught.
    [Fact]
    public void A_changed_NIST_certificate_chain_is_caught()
    {
        var result = Read(".result.yaml");
        int start = result.IndexOf("            issuers: |\n");
        Assert.True(start > 0);
        int rootStart = result.IndexOf("-----BEGIN CERTIFICATE-----", result.IndexOf("-----END CERTIFICATE-----", start));
        int rootEnd = result.IndexOf("-----END CERTIFICATE-----", rootStart) + "-----END CERTIFICATE-----\n".Length;
        var lineStart = result.LastIndexOf('\n', rootStart) + 1;
        var withoutRoot = result[..lineStart] + result[rootEnd..];
        NotVerified(Check(Read(".draw.yaml"), withoutRoot), "isn't trusted: the last certificate in its chain");

        var nist = File.ReadAllText(Path.Combine(TestFiles.TestData, "nist", "certificate.pem")).Trim().Split('\n');
        var otherChain = result[..lineStart] + string.Concat(nist.Select(l => "              " + l.TrimEnd('\r') + "\n")) + result[lineStart..];
        Assert.False(Check(Read(".draw.yaml"), otherChain).Verified);
    }

    [Fact]
    public void The_Nepean_fingerprint_files_are_right()
    {
        foreach (var ending in new[] { ".draw.yaml", ".result.yaml" })
            Assert.Equal(Draw.FingerprintFile(Draw.Sha256Hex(File.ReadAllBytes(TestFiles.Nepean(ending))), "nepean-2026" + ending),
                Read(ending + ".sha256"));
    }

    [Fact]
    public void A_result_from_all_four_sources_verifies()
    {
        var (published, result) = AllFour.Value;
        var r = Check(published, result);
        Verified(r);
        Assert.Contains(r.Checked, c => c.StartsWith("Draws: drew 2 draws again."));
    }

    [Fact]
    public void A_result_with_a_NIST_source_left_out_verifies_and_says_what_it_cannot_show()
    {
        // No pulse at all after this time: left out, and the draw result
        // can't show that NIST published nothing.
        var (published, result, _) = SharedSeedTests.PublishAndDraw("  nist: 2026-12-20 11:00\n  bitcoin: 980062\n");
        var r = Check(published, result);
        Verified(r);
        Assert.Contains(r.Checked, c => c.StartsWith("Seed: nist at 2026-12-20T11:00:00+11:00: left out. NIST published no pulse"));
        Assert.Contains(r.NotChecked, c => c.Contains("NIST published no more pulses"));
    }

    [Fact]
    public void An_invalid_pulse_skipped_in_the_window_verifies()
    {
        // 09:41 is invalid, so 09:42 is used.
        var (published, result, _) = SharedSeedTests.PublishAndDraw("  nist: 2026-12-14 20:41\n  nist_window_minutes: 2\n",
            SharedSeedTests.Internet(SharedSeedTests.P40, SharedSeedTests.Broken41(), SharedSeedTests.P42));
        var r = Check(published, result);
        Verified(r);
        Assert.Contains(r.Checked, c => c.Contains("after skipping 1 invalid pulse"));
    }

    [Fact]
    public void A_NIST_window_with_only_an_invalid_pulse_verifies_as_left_out()
    {
        // 09:41 is invalid, and 09:42 is after the window: the pulse after
        // the window is in the evidence, so nothing is left unshown. A request
        // gives whole minutes; a published draw file can give any second.
        var (published, result, _) = SharedSeedTests.PublishAndDraw("  nist: 2026-12-14 20:41\n  nist_window_minutes: 1\n  bitcoin: 980062\n",
            SharedSeedTests.Internet(SharedSeedTests.P40, SharedSeedTests.Broken41(), SharedSeedTests.P42),
            p => p.Replace("2026-12-14T20:41:00+11:00", "2026-12-14T20:40:30+11:00"));
        var r = Check(published, result);
        Verified(r);
        Assert.Contains(r.Checked, c => c.Contains("left out. NIST published no valid pulse"));
        Assert.DoesNotContain(r.NotChecked, c => c.Contains("no more pulses"));
    }

    [Fact]
    public void A_result_made_by_another_version_verifies()
    {
        // The version is written into the draw result, but doesn't affect the draw.
        var (published, result) = AllFour.Value;
        Assert.Contains("version: \"test\"", result);
        Verified(Check(published, result));
    }

    // ---------------------------------------------------- bad results

    // Changes one hex digit: the first after the first match of the pattern.
    static string Flip(string text, string pattern)
    {
        var m = Regex.Match(text, pattern);
        Assert.True(m.Success, $"No match for {pattern}");
        int i = m.Index + m.Length;
        char c = text[i];
        return text[..i] + (c == '0' ? '1' : '0') + text[(i + 1)..];
    }

    [Theory]
    [InlineData(@"combined: """, "differ from line")]
    [InlineData(@"\n    bitcoin 944417 ", "differ from line")]                     // the hashed text
    [InlineData(@"evidence:\n        previous:\n(.*\n)*?\s+signature_value: """, "evidence doesn't hold up")]
    [InlineData(@"\n        pulse:\n(.*\n)*?\s+signature_value: """, "but its evidence gives none")]  // the pulse used
    [InlineData(@"\n        pulse:\n(.*\n)*?\s+local_random_value: """, "but its evidence gives none")]
    [InlineData(@"header: """, "header doesn't give the hash")]     // a Bitcoin header
    [InlineData(@"\n        signature: """, "isn't valid")]                       // drand
    [InlineData(@"\n        randomness: """, "isn't valid")]
    [InlineData(@"\n        round: 2766221", "first round at or after the time is 27662212")]
    [InlineData(@"gasUsed: ""0x", "doesn't give the hash")]                         // Ethereum
    [InlineData(@"mixHash: ""0x", "doesn't give the hash")]
    [InlineData(@"\n    draw_seed: """, "differ from line")]
    [InlineData(@"\n    seed: """, "differ from line")]                              // a draw's seed
    [InlineData(@"\n      value: """, "but its evidence gives the value")]      // a value, its evidence unchanged
    [InlineData(@"\n  fingerprint: """, "This isn't the published draw file it was made from")]
    public void Any_change_to_a_value_or_its_evidence_is_caught(string where, string message)
    {
        NotVerified(Check(Read(".draw.yaml"), Flip(Read(".result.yaml"), where)), message);
    }

    [Fact]
    public void A_changed_order_is_caught()
    {
        string result = Read(".result.yaml");
        string swapped = result.Replace("entry: \"WILDE", "entry: \"\u0001").Replace("entry: \"HERCUS", "entry: \"WILDE")
            .Replace("entry: \"\u0001", "entry: \"HERCUS");
        Assert.NotEqual(result, swapped);
        NotVerified(Check(Read(".draw.yaml"), swapped), "differ from line");
    }

    [Fact]
    public void A_different_published_draw_file_is_caught()
    {
        var (published, _) = AllFour.Value;
        NotVerified(Check(published, Read(".result.yaml")), "This isn't the published draw file it was made from");
    }

    [Fact]
    public void A_published_draw_file_that_does_not_hold_up_is_caught()
    {
        string changed = Read(".draw.yaml").Replace("\"HUTCHISON, Tracee\"", "\"HUTCHISON,  Tracee\"");
        NotVerified(Check(changed, Read(".result.yaml")), "The published draw file doesn't hold up");
    }

    [Fact]
    public void A_seed_source_left_out_of_the_result_is_caught()
    {
        string result = Read(".result.yaml");
        int from = result.IndexOf("    - source: \"ethereum\"", StringComparison.Ordinal);
        int to = result.IndexOf("draws:\n", StringComparison.Ordinal);
        NotVerified(Check(Read(".draw.yaml"), result[..from] + result[to..]), "lists 3 seed source(s), but the published draw file names 4");
    }

    [Fact]
    public void Sources_in_another_order_are_caught()
    {
        string result = Read(".result.yaml").Replace("- source: \"drand\"", "- source: \"x\"")
            .Replace("- source: \"ethereum\"", "- source: \"drand\"");
        NotVerified(Check(Read(".draw.yaml"), result), "Seed source 3 in the draw result is x");
    }

    [Fact]
    public void Windows_line_endings_and_a_byte_order_mark_are_caught()
    {
        string published = Read(".draw.yaml"), result = Read(".result.yaml");
        NotVerified(Check(published, result.Replace("\n", "\r\n")), "Windows line endings");
        NotVerified(Check(published, "\uFEFF" + result), "byte order mark");
    }

    [Fact]
    public void Another_method_is_named()
    {
        NotVerified(Check(Read(".draw.yaml"), Read(".result.yaml").Replace($"method: \"{Draw.Method}\"", "method: \"VerifiableDraw v2\"")),
            "made by the method \"VerifiableDraw v2\"");
    }

    [Theory]
    [InlineData("")]
    [InlineData("not: [yaml")]
    [InlineData("method: \"text\"\n")]
    [InlineData("draws:\n")]
    public void A_file_that_is_not_a_draw_result_is_caught(string text)
    {
        Assert.False(Check(Read(".draw.yaml"), text).Verified);
    }

    [Fact]
    public void A_broken_number_in_the_evidence_is_caught()
    {
        NotVerified(Check(Read(".draw.yaml"), Regex.Replace(Read(".result.yaml"), @"blocks_on_top: \d+", "blocks_on_top: two")),
            "isn't a number");
    }

    // ------------------------------------------------------ the command

    static (int Exit, string Output, string Errors) Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        int exit = Cli.Run(args, output, errors, "test");
        return (exit, output.ToString(), errors.ToString());
    }

    [Fact]
    public void Verify_command_checks_the_published_files()
    {
        // NIST's certificate is checked against the chain in the evidence.
        string published = TestFiles.Nepean(".draw.yaml"), result = TestFiles.Nepean(".result.yaml");
        var (exit, text, errors) = Run("verify", published, result, "--fingerprint",
            "F2D84A320E38552C057AA422D9911F9FE64F312A5B93B63FFAAAE93ABF4C3AFC");
        Assert.True(exit == 0, text + errors);
        Assert.Contains("its fingerprint is the one given with --fingerprint", text);
        Assert.Contains("Not shown by the draw result: ethereum at", text);
        Assert.Contains($"Note: the draw result was made by version {TestFiles.ExampleVersion}", text);
        Assert.EndsWith("Verified.\n", text.ReplaceLineEndings("\n"));

        (exit, text, _) = Run("verify", published, result, "--fingerprint", new string('0', 64));
        Assert.Equal(1, exit);
        Assert.Contains("NOT VERIFIED: The published draw file's fingerprint isn't 0000", text);
        Assert.DoesNotContain("Verified.", text);
    }

    [Theory]
    [InlineData()]
    [InlineData("only.yaml")]
    [InlineData("a.yaml", "b.yaml", "c.yaml")]
    [InlineData("a.yaml", "b.yaml", "--seed", "00")]
    [InlineData("a.yaml", "b.yaml", "--fingerprint", "abc")]
    [InlineData("a.yaml", "b.yaml", "--fingerprint")]
    public void Verify_command_rejects_bad_arguments(params string[] args)
    {
        var (exit, output, _) = Run(new[] { "verify" }.Concat(args).ToArray());
        Assert.Equal(1, exit);
        Assert.Equal("", output);
    }

    [Fact]
    public void Verify_command_says_when_a_file_cannot_be_read()
    {
        var (exit, _, errors) = Run("verify", TestFiles.Nepean(".draw.yaml"), "/no/such/folder/out.yaml");
        Assert.Equal(1, exit);
        Assert.Contains("Can't read the file", errors);
    }
}
