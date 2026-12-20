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

    // The version written in the Nepean example files, as in the user guides.
    public const string ExampleVersion = "3.0.0+0123456789abcdef0123456789abcdef01234567";

    // The repository's top folder, found by walking up from the test program.
    public static string RepoRoot { get; } = FindRepoRoot();

    public static string TestData => Path.Combine(RepoRoot, "BallotDraw", "Code", "VerifiableDraw", "Tests", "TestData");

    // The user guides' examples: each a draw request, its published draw
    // file and its draw result, with their fingerprint files.
    public static string Examples => Path.Combine(RepoRoot, "BallotDraw", "UserDoc", "Examples");

    // A file of the Nepean example: ending is ".request.yaml", ".draw.yaml",
    // ".draw.yaml.sha256", ".result.yaml" or ".result.yaml.sha256".
    public static string Nepean(string ending) => Path.Combine(Examples, "nepean-2026", "nepean-2026" + ending);

    // A file of a full state election example, with the same endings.
    public static string State(int year, string ending) =>
        Path.Combine(Examples, $"state-{year}", $"candidates_{year}" + ending);

    public static string StateRequest(int year) => State(year, ".request.yaml");

    // The certificates that issued NIST's test certificate (TestData/nist/
    // certificate.pem): DigiCert's intermediate, then its root.
    public static List<System.Security.Cryptography.X509Certificates.X509Certificate2> NistIssuers()
    {
        var c = new System.Security.Cryptography.X509Certificates.X509Certificate2Collection();
        c.ImportFromPem(File.ReadAllText(Path.Combine(TestData, "nist", "issuers.pem")));
        return c.Cast<System.Security.Cryptography.X509Certificates.X509Certificate2>().ToList();
    }

    // A trust check for tests: trusts NIST's certificate, without this
    // computer's certificate authorities, and gives its saved issuers.
    public static VerifiableDraw.Sources.CertificateTrust NistTrust(
        System.Security.Cryptography.X509Certificates.X509Certificate2 certificate, DateTimeOffset at) =>
        new(null, NistIssuers());

    // A seed made from any text, for tests that need many different seeds.
    public static byte[] SeedFrom(string text) => SHA256.HashData(Encoding.UTF8.GetBytes(text));

    // Writes text to a new temporary file and returns its path.
    public static string TempFile(string text)
    {
        var path = Path.Combine(Path.GetTempPath(), $"verifiabledraw-test-{Guid.NewGuid():N}.yaml");
        File.WriteAllText(path, text, new UTF8Encoding(false));
        return path;
    }

    // A new, empty temporary folder.
    public static string TempDir()
    {
        var path = Path.Combine(Path.GetTempPath(), $"verifiabledraw-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    static string FindRepoRoot()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "BallotDraw", "Code", "VerifiableDraw")))
                return d.FullName;
        throw new DirectoryNotFoundException("Can't find the repository folder.");
    }
}
