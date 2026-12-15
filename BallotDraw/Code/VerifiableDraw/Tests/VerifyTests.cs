using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace VerifiableDraw.Tests;

// Tests for the verify command: a real output, drawn from the saved NIST
// pulses, Bitcoin headers, drand round and Ethereum blocks, must verify
// without any website, and any change to it, or to its input, must not.
public class VerifyTests
{
    static readonly string Altona = Path.Combine(TestFiles.TestData, "input", "candidates_2018_Altona.yaml");

    // Draws the input with the fake servers. Returns the output.
    static string DrawFile(string input, params string[] extra)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        int exit = Cli.Run(new[] { "draw", input }.Concat(extra).ToArray(), output, errors, "test",
            SharedSeedTests.Internet(), () => SharedSeedTests.Later);
        Assert.True(exit == 0, errors.ToString());
        return output.ToString();
    }

    // An input file with the given seed section, and its output.
    static (byte[] Input, string Output) Drawn(string seedSection, params string[] nistPulses)
    {
        var path = SharedSeedTests.InputWithSeed(seedSection);
        try
        {
            var output = new StringWriter();
            var errors = new StringWriter();
            var http = nistPulses.Length == 0 ? SharedSeedTests.Internet() : SharedSeedTests.Internet(nistPulses);
            int exit = Cli.Run(new[] { "draw", path }, output, errors, "test", http, () => SharedSeedTests.Later);
            Assert.True(exit == 0, errors.ToString());
            return (File.ReadAllBytes(path), output.ToString());
        }
        finally { File.Delete(path); }
    }

    static readonly Lazy<(byte[] Input, string Output)> AllFour = new(() => Drawn(SharedSeedTests.AllSources));

    // NIST's certificate is trusted for these tests, so they need no network.
    static VerifyReport Check(byte[] input, string output) =>
        Verify.Run(input, Encoding.UTF8.GetBytes(output), (_, _) => null);

    static void Verified(VerifyReport r) => Assert.True(r.Verified, r.Failure);

    // ---------------------------------------------------- good outputs

    [Fact]
    public void An_output_from_all_four_sources_verifies()
    {
        var (input, output) = AllFour.Value;
        var r = Check(input, output);
        Verified(r);
        Assert.Contains(r.Checked, c => c.StartsWith("Seed: nist at 2026-12-14T20:41:30+11:00: used, 4811afff"));
        Assert.Contains(r.Checked, c => c.StartsWith("Seed: bitcoin block 980062: used, 00000000000000000001ac89"));
        Assert.Contains(r.Checked, c => c.StartsWith("Seed: drand at 2026-12-14T11:00:00+11:00: used, dabd2c15"));
        Assert.Contains(r.Checked, c => c.StartsWith("Seed: ethereum at 2026-12-14T00:00:00Z: used, f498137e"));
        Assert.Contains(r.Checked, c => c.StartsWith("Ballots: drew 1 district again."));
        Assert.Contains(r.NotChecked, c => c.Contains("still in Bitcoin's main chain"));
        Assert.Contains(r.NotChecked, c => c.Contains("was finalized"));
        Assert.Contains(r.NotChecked, c => c.Contains("trusted certificate authorities"));
    }

    [Fact]
    public void Verify_command_checks_the_published_files()
    {
        // With the real check of NIST's certificate, as at the pulse's time.
        var (input, output) = AllFour.Value;
        var inputPath = TestFiles.TempFile(Encoding.UTF8.GetString(input));
        var outputPath = TestFiles.TempFile(output);
        try
        {
            string sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(input));
            var (exit, text, errors) = Run("verify", inputPath, outputPath, "--input-sha256", sha.ToUpperInvariant());
            Assert.True(exit == 0, text + errors);
            Assert.Contains("its SHA-256 is the published one", text);
            Assert.Contains("Not shown by the output file: ethereum at", text);
            Assert.EndsWith("Verified.\n", text.ReplaceLineEndings("\n"));

            (exit, text, _) = Run("verify", inputPath, outputPath, "--input-sha256", new string('0', 64));
            Assert.Equal(1, exit);
            Assert.Contains("NOT VERIFIED: The input file's SHA-256 isn't 0000", text);
            Assert.DoesNotContain("Verified.", text);
        }
        finally
        {
            File.Delete(inputPath);
            File.Delete(outputPath);
        }
    }

    [Theory]
    [InlineData()]
    [InlineData("only.yaml")]
    [InlineData("a.yaml", "b.yaml", "c.yaml")]
    [InlineData("a.yaml", "b.yaml", "--seed", "00")]
    [InlineData("a.yaml", "b.yaml", "--input-sha256", "abc")]
    public void Verify_command_rejects_bad_arguments(params string[] args)
    {
        var (exit, output, _) = Run(new[] { "verify" }.Concat(args).ToArray());
        Assert.Equal(1, exit);
        Assert.Equal("", output);
    }

    [Fact]
    public void Verify_command_says_when_a_file_cannot_be_read()
    {
        var (exit, _, errors) = Run("verify", Altona, "/no/such/folder/out.yaml");
        Assert.Equal(1, exit);
        Assert.Contains("Can't read the file", errors);
    }

    [Fact]
    public void An_output_with_a_NIST_source_left_out_verifies_and_says_what_it_cannot_show()
    {
        // No pulse at all after this time: left out, and the output can't
        // show that NIST published nothing.
        var (input, output) = Drawn("seed:\n  - type: \"nist\"\n    time: \"2026-12-20T00:00:00Z\"\n"
            + "  - type: \"bitcoin\"\n    height: 980062\n");
        var r = Check(input, output);
        Verified(r);
        Assert.Contains(r.Checked, c => c.StartsWith("Seed: nist at 2026-12-20T00:00:00Z: left out. NIST published no pulse"));
        Assert.Contains(r.NotChecked, c => c.Contains("NIST published no more pulses"));
    }

    [Fact]
    public void An_invalid_pulse_skipped_in_the_window_verifies()
    {
        // 09:41 is invalid, so 09:42 is used.
        var (input, output) = Drawn("seed:\n  - type: \"nist\"\n    time: \"2026-12-14T09:40:30Z\"\n    window_minutes: 2\n",
            SharedSeedTests.P40, SharedSeedTests.Broken41(), SharedSeedTests.P42);
        var r = Check(input, output);
        Verified(r);
        Assert.Contains(r.Checked, c => c.Contains("after skipping 1 invalid pulse"));
    }

    [Fact]
    public void A_NIST_window_with_only_an_invalid_pulse_verifies_as_left_out()
    {
        // 09:41 is invalid, and 09:42 is after the window: the pulse after
        // the window is in the evidence, so nothing is left unshown.
        var (input, output) = Drawn("seed:\n  - type: \"nist\"\n    time: \"2026-12-14T09:40:30Z\"\n    window_minutes: 1\n"
            + "  - type: \"bitcoin\"\n    height: 980062\n",
            SharedSeedTests.P40, SharedSeedTests.Broken41(), SharedSeedTests.P42);
        var r = Check(input, output);
        Verified(r);
        Assert.Contains(r.Checked, c => c.Contains("left out. NIST published no valid pulse"));
        Assert.DoesNotContain(r.NotChecked, c => c.Contains("no more pulses"));
    }

    [Fact]
    public void An_output_drawn_with_a_given_seed_verifies_when_the_input_names_no_sources()
    {
        var input = File.ReadAllBytes(Altona);
        var r = Check(input, File.ReadAllText(Path.Combine(TestFiles.TestData, "expected", "candidates_2018_Altona.result.yaml")));
        Verified(r);
        Assert.Contains(r.NotChecked, c => c.Contains("the seed was given directly"));
    }

    // ---------------------------------------------------- bad outputs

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
    [InlineData(@"\n      bitcoin 980062 ", "differ from line")]                     // the hashed text
    [InlineData(@"nist:\n          previous:\n(.*\n)*?\s+signature_value: """, "evidence doesn't hold up")]
    [InlineData(@"\n          pulse:\n(.*\n)*?\s+signature_value: """, "but its evidence gives none")]  // the pulse used
    [InlineData(@"\n          pulse:\n(.*\n)*?\s+local_random_value: """, "but its evidence gives none")]
    [InlineData(@"header: """, "header doesn't give the hash")]     // a Bitcoin header
    [InlineData(@"\n          signature: """, "isn't valid")]                       // drand
    [InlineData(@"\n          randomness: """, "isn't valid")]
    [InlineData(@"\n          round: 3480101", "first round at or after the time is 34801012")]
    [InlineData(@"gasUsed: ""0x", "doesn't give the hash")]                         // Ethereum
    [InlineData(@"mixHash: ""0x", "doesn't give the hash")]
    [InlineData(@"\n    seed: """, "differ from line")]                              // a seat seed
    [InlineData(@"\n        value: """, "but its evidence gives the value")]      // a value, its evidence unchanged
    public void Any_change_to_a_value_or_its_evidence_is_caught(string where, string message)
    {
        var (input, output) = AllFour.Value;
        var r = Check(input, Flip(output, where));
        Assert.False(r.Verified);
        Assert.Contains(message, r.Failure);
    }

    [Fact]
    public void A_changed_ballot_is_caught()
    {
        var (input, output) = AllFour.Value;
        var m = Regex.Matches(output, @"\n        name: ""([^""]*)""");
        Assert.True(m.Count >= 2);
        // Swap the first two candidates' names.
        string a = m[0].Groups[1].Value, b = m[1].Groups[1].Value;
        string swapped = output.Replace($"name: \"{a}\"", "name: \"\u0001\"").Replace($"name: \"{b}\"", $"name: \"{a}\"")
            .Replace("name: \"\u0001\"", $"name: \"{b}\"");
        Assert.NotEqual(output, swapped);
        var r = Check(input, swapped);
        Assert.False(r.Verified);
        Assert.Contains("differ from line", r.Failure);
    }

    [Fact]
    public void A_different_input_file_is_caught()
    {
        var (input, output) = AllFour.Value;
        var changed = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(input) + "# a comment\n");
        var r = Check(changed, output);
        Assert.False(r.Verified);
        Assert.Contains("This isn't the input file it was drawn from", r.Failure);
    }

    [Fact]
    public void A_seed_source_left_out_of_the_output_is_caught()
    {
        var (input, output) = AllFour.Value;
        // Take the input's last source away: the output still lists all four.
        var text = Encoding.UTF8.GetString(input);
        int i = text.IndexOf("  - type: \"ethereum\"", StringComparison.Ordinal);
        var fewer = Encoding.UTF8.GetBytes(text[..i] + text[text.IndexOf("assembly:", StringComparison.Ordinal)..]);
        var r = Check(fewer, output);
        Assert.False(r.Verified);
        Assert.Contains("SHA-256", r.Failure);
    }

    [Fact]
    public void An_output_drawn_with_a_given_seed_is_not_the_draw_the_input_sets_out()
    {
        var path = SharedSeedTests.InputWithSeed(SharedSeedTests.AllSources);
        try
        {
            string output = DrawFile(path, "--seed", TestFiles.TestSeedHex);
            var r = Check(File.ReadAllBytes(path), output);
            Assert.False(r.Verified);
            Assert.Contains("given directly (--seed)", r.Failure);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Sources_in_the_output_but_not_the_input_are_caught()
    {
        var (_, output) = AllFour.Value;
        // An input without a seed section can't have this output: its SHA-256 differs.
        var r = Check(File.ReadAllBytes(Altona), output);
        Assert.False(r.Verified);
    }

    [Fact]
    public void Windows_line_endings_and_a_byte_order_mark_are_caught()
    {
        var (input, output) = AllFour.Value;
        Assert.Contains("Windows line endings", Check(input, output.Replace("\n", "\r\n")).Failure);
        Assert.Contains("byte order mark", Check(input, "﻿" + output).Failure);
    }

    [Fact]
    public void Another_method_is_named()
    {
        var (input, output) = AllFour.Value;
        var r = Check(input, output.Replace($"method: \"{Draw.Method}\"", "method: \"VerifiableDraw v1\""));
        Assert.False(r.Verified);
        Assert.Contains("made by the method \"VerifiableDraw v1\"", r.Failure);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not: [yaml")]
    [InlineData("draw: \"text\"\n")]
    [InlineData("assembly:\n")]
    public void A_file_that_is_not_an_output_is_caught(string text)
    {
        var r = Check(File.ReadAllBytes(Altona), text);
        Assert.False(r.Verified);
    }

    [Fact]
    public void A_broken_number_in_the_evidence_is_caught()
    {
        var (input, output) = AllFour.Value;
        var r = Check(input, Regex.Replace(output, @"blocks_on_top: \d+", "blocks_on_top: two"));
        Assert.False(r.Verified);
        Assert.Contains("isn't a number", r.Failure);
    }

    static (int Exit, string Output, string Errors) Run(params string[] args)
    {
        var output = new StringWriter();
        var errors = new StringWriter();
        int exit = Cli.Run(args, output, errors, "test");
        return (exit, output.ToString(), errors.ToString());
    }
}
