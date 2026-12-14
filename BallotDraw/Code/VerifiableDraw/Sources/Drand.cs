using System;
using System.Buffers.Binary;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using static Nethermind.Crypto.Bls;

namespace VerifiableDraw.Sources
{
    // One drand round, as published.
    public record DrandRound(ulong Round, DateTimeOffset Time, string Signature, string Randomness, string Relay);

    // Gets the drand "quicknet" value for a given time, and checks it.
    //
    // drand is run by the League of Entropy, a group of independent
    // organisations. Each round's value is a threshold BLS signature over
    // the round number: a set number of members must cooperate to make it,
    // and there is only one valid signature for each round, so nobody can
    // choose it, even by delaying it. The value (randomness) is the SHA-256
    // of the signature.
    //
    // The rule: the first round whose time is at or after the given time.
    // Rounds come at fixed times (every 3 seconds from the chain's genesis),
    // so the round is known in advance from the time alone.
    //
    // Checks: the signature is valid for the round under the quicknet group's
    // public key (fixed in this program, and checked against what the relay
    // says), and the randomness is the SHA-256 of the signature. The relay
    // that serves the round doesn't need to be trusted: a wrong value can't
    // pass the signature check.
    //
    // There is no window. The value for a round can't change, and if the
    // network is late, the round is still produced when it catches up. So
    // the draw waits.
    public class Drand
    {
        // The quicknet chain: its hash, public key and timing, as published
        // by the League of Entropy (see the readme).
        public const string ChainHash = "52db9ba70e0cc0f6eaf7803dd07447a1f5477735fd3f661792ba94600c84e971";
        public const string PublicKey = "83cf0f2896adee7eb8b5f01fcad3912212c437e0073e911fb90022d3e760183c8c4b450b6a0a6c3ac6a5776a2d1064510d1fec758c921cc22b0e17e63aaf4bcb5ed66304de9cf809bd274ca73bab4af5a6e9c76a4bc09e76eae8991ef5ece45a";
        public const string Scheme = "bls-unchained-g1-rfc9380";
        public const long GenesisTime = 1692803367;
        public const int Period = 3;

        // The domain separation tag for hashing to the curve, as the scheme defines.
        static readonly byte[] Dst = Encoding.ASCII.GetBytes("BLS_SIG_BLS12381G1_XMD:SHA-256_SSWU_RO_NUL_");

        // Public relays run by different organisations. Any one is enough.
        public static readonly string[] DefaultRelays =
        {
            "https://api.drand.sh",
            "https://drand.cloudflare.com",
            "https://api2.drand.sh",
        };

        readonly HttpClient http;
        readonly string[] relays;

        public Drand(HttpClient http, params string[] relays)
        {
            this.http = http;
            this.relays = (relays == null || relays.Length == 0 ? DefaultRelays : relays).Select(r => r.TrimEnd('/')).ToArray();
        }

        // The first round whose time is at or after the given time.
        public static ulong RoundAt(DateTimeOffset time)
        {
            long t = (time.ToUnixTimeMilliseconds() + 999) / 1000; // whole seconds, rounded up
            if (t <= GenesisTime)
                return 1;
            return (ulong)((t - GenesisTime + Period - 1) / Period) + 1;
        }

        public static DateTimeOffset TimeOf(ulong round) =>
            DateTimeOffset.FromUnixTimeSeconds(GenesisTime + (long)(round - 1) * Period);

        public async Task<DrandRound> GetRoundAtOrAfterAsync(DateTimeOffset time, DateTimeOffset now)
        {
            ulong round = RoundAt(time);
            var roundTime = TimeOf(round);
            if (now < roundTime)
                throw new SeedSourceException($"drand round {round} is due at {Utc(roundTime)}; it's not out yet.");

            string problems = "";
            foreach (var relay in relays)
            {
                string json;
                try
                {
                    json = await GetAsync($"{relay}/{ChainHash}/public/{round}");
                }
                catch (SeedSourceException e)
                {
                    problems += "\n  " + e.Message;
                    continue;
                }
                if (json == null)
                {
                    problems += $"\n  {Host(relay)} doesn't have round {round} yet.";
                    continue;
                }
                var result = Parse(json, relay);
                if (result.Round != round)
                    throw new SeedSourceException($"{Host(relay)} gave round {result.Round} when asked for round {round}.");
                string problem = Problem(result.Round, result.Signature, result.Randomness);
                if (problem != null)
                    throw new SeedSourceException($"{Host(relay)}'s round {round} isn't valid: {problem}");
                return result with { Time = roundTime };
            }
            throw new SeedSourceException($"Couldn't get drand round {round} from any relay:{problems}");
        }

        static DrandRound Parse(string json, string relay)
        {
            try
            {
                using var d = JsonDocument.Parse(json);
                var r = d.RootElement;
                return new DrandRound(r.GetProperty("round").GetUInt64(), default,
                    r.GetProperty("signature").GetString().ToLowerInvariant(),
                    r.GetProperty("randomness").GetString().ToLowerInvariant(), Host(relay));
            }
            catch (Exception e) when (e is JsonException || e is System.Collections.Generic.KeyNotFoundException
                                      || e is InvalidOperationException || e is FormatException)
            {
                throw new SeedSourceException($"{Host(relay)}'s reply isn't a drand round: {e.Message}");
            }
        }

        // What's wrong with a round, or null if it's valid: the signature must
        // be valid for the round under the group's key, and the randomness
        // must be its SHA-256.
        public static string Problem(ulong round, string signatureHex, string randomnessHex)
        {
            byte[] signature;
            try
            {
                signature = Convert.FromHexString(signatureHex);
            }
            catch (FormatException)
            {
                return "its signature isn't hexadecimal.";
            }
            if (!SignatureIsValid(round, signature))
                return "the group's signature isn't valid for this round.";
            if (!string.Equals(Convert.ToHexStringLower(SHA256.HashData(signature)), randomnessHex, StringComparison.OrdinalIgnoreCase))
                return "its randomness isn't the SHA-256 of its signature.";
            return null;
        }

        // BLS signature check, with signatures on G1 and the key on G2:
        // e(signature, G2 generator) must equal e(H(SHA-256(round)), key),
        // where the round is 8 bytes, most significant first.
        public static bool SignatureIsValid(ulong round, byte[] signature)
        {
            if (signature.Length != 48)
                return false;
            try
            {
                var key = new P2Affine(Convert.FromHexString(PublicKey));
                var sig = new P1Affine(signature);
                if (!key.InGroup() || !sig.InGroup())
                    return false;
                Span<byte> roundBytes = stackalloc byte[8];
                BinaryPrimitives.WriteUInt64BigEndian(roundBytes, round);
                byte[] message = SHA256.HashData(roundBytes);
                var point = new P1().HashTo(message, Dst, ReadOnlySpan<byte>.Empty);
                return PT.FinalVerify(new PT(sig, P2Affine.Generator()), new PT(new P1Affine(point), key));
            }
            catch (BlsException)
            {
                return false;
            }
        }

        // The page at the URL, or null if the relay says there's nothing there.
        async Task<string> GetAsync(string url)
        {
            HttpResponseMessage response;
            try
            {
                response = await http.GetAsync(url);
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException)
            {
                throw new SeedSourceException($"Can't reach {Host(url)}: {e.Message}");
            }
            using (response)
            {
                if (response.StatusCode == HttpStatusCode.NotFound || (int)response.StatusCode == 425)
                    return null;
                if (!response.IsSuccessStatusCode)
                    throw new SeedSourceException($"{Host(url)} answered {(int)response.StatusCode} {response.ReasonPhrase}.");
                return await response.Content.ReadAsStringAsync();
            }
        }

        static string Host(string url) => new Uri(url).Host;

        static string Utc(DateTimeOffset t) => t.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
    }
}
