using System.Security.Cryptography;
using System.Text;

namespace VerifiableDraw.Tests;

// Shared values and file locations for the tests.
static class TestFiles
{
    // SHA-256 of the text "test seed". Check it with:
    //   printf 'test seed' | sha256sum
    public const string TestSeedHex = "235be5ab8ea6a27a89e1b5c8b98a53eac4a791f3263c173420aba8dea3283363";

    public static byte[] TestSeed => Convert.FromHexString(TestSeedHex);

    // The repository's top folder, found by walking up from the test program.
    public static string RepoRoot { get; } = FindRepoRoot();

    public static string TestData => Path.Combine(RepoRoot, "BallotDraw", "Code", "VerifiableDraw", "Tests", "TestData");

    public static string Candidates(int year) => Path.Combine(RepoRoot, "Data", "Candidates", $"candidates_{year}.yaml");

    // A seed made from any text, for tests that need many different seeds.
    public static byte[] SeedFrom(string text) => SHA256.HashData(Encoding.UTF8.GetBytes(text));

    // Writes text to a new temporary file and returns its path.
    public static string TempFile(string text)
    {
        var path = Path.Combine(Path.GetTempPath(), $"verifiabledraw-test-{Guid.NewGuid():N}.yaml");
        File.WriteAllText(path, text, new UTF8Encoding(false));
        return path;
    }

    static string FindRepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "Data", "Candidates"))
                && Directory.Exists(Path.Combine(d.FullName, "BallotDraw")))
                return d.FullName;
        throw new DirectoryNotFoundException("Can't find the repository folder.");
    }
}
