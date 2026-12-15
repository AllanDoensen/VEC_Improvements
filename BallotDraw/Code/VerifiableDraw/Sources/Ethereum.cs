using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace VerifiableDraw.Sources
{
    // An Ethereum block header, as a provider gives it: every field, in order.
    public class EthereumHeader
    {
        // The header's fields in the order Ethereum encodes them. Each upgrade
        // of Ethereum has added fields at the end; a header has a leading run
        // of them (21 since the "Prague" upgrade of May 2025).
        public static readonly string[] FieldOrder =
        {
            "parentHash", "sha3Uncles", "miner", "stateRoot", "transactionsRoot", "receiptsRoot", "logsBloom",
            "difficulty", "number", "gasLimit", "gasUsed", "timestamp", "extraData", "mixHash", "nonce",
            "baseFeePerGas", "withdrawalsRoot", "blobGasUsed", "excessBlobGas", "parentBeaconBlockRoot", "requestsHash",
        };

        // Fields that are numbers: encoded without leading zeros.
        static readonly HashSet<string> Numbers = new()
            { "difficulty", "number", "gasLimit", "gasUsed", "timestamp", "baseFeePerGas", "blobGasUsed", "excessBlobGas" };

        // Things a provider returns with a block that aren't part of its header.
        static readonly HashSet<string> NotHeader = new()
            { "hash", "size", "totalDifficulty", "transactions", "uncles", "withdrawals" };

        public List<(string Name, string Value)> Fields { get; private set; }
        public string GivenHash { get; private set; }

        string Field(string name) => Fields.First(f => f.Name == name).Value;
        public long Number => Convert.ToInt64(Field("number"), 16);
        public long Timestamp => Convert.ToInt64(Field("timestamp"), 16);
        public string ParentHash => Field("parentHash")[2..].ToLowerInvariant();
        // Since the merge this field holds "prevRandao": the RANDAO value
        // as it stood after the block before this one.
        public string PrevRandao => Field("mixHash")[2..].ToLowerInvariant();

        public static EthereumHeader Parse(JsonElement block)
        {
            var fields = new List<(string, string)>();
            var names = block.EnumerateObject().Select(p => p.Name).Where(n => !NotHeader.Contains(n)).ToList();
            var unknown = names.Where(n => !FieldOrder.Contains(n)).ToList();
            if (unknown.Count > 0)
                throw new SeedSourceException($"The Ethereum block has fields this program doesn't know ({string.Join(", ", unknown)}). "
                    + "Ethereum has probably been upgraded, and this program needs updating to match.");
            int count = FieldOrder.TakeWhile(names.Contains).Count();
            if (count < 16 || names.Count != count)
                throw new SeedSourceException("The Ethereum block's header fields aren't in a form this program knows.");
            foreach (var name in FieldOrder.Take(count))
                fields.Add((name, block.GetProperty(name).GetString()));
            return new EthereumHeader
            {
                Fields = fields,
                GivenHash = block.TryGetProperty("hash", out var h) ? h.GetString()[2..].ToLowerInvariant() : null,
            };
        }

        // A header from its fields, as written in an output file, with the hash given for it.
        public static EthereumHeader FromFields(List<(string Name, string Value)> fields, string givenHash = null) =>
            new() { Fields = fields, GivenHash = givenHash };

        // The block's hash, worked out from its fields: Keccak-256 of the
        // fields, RLP-encoded.
        public string ComputeHash()
        {
            var items = Fields.Select(f =>
            {
                string hex = f.Value.StartsWith("0x", StringComparison.Ordinal) ? f.Value[2..] : f.Value;
                if (Numbers.Contains(f.Name))
                {
                    hex = hex.TrimStart('0');
                    if (hex.Length % 2 == 1)
                        hex = "0" + hex;
                }
                return Rlp.Item(Convert.FromHexString(hex));
            });
            return Convert.ToHexStringLower(Keccak.Hash256(Rlp.List(items)));
        }
    }

    // What the draw gets from Ethereum: the first block at or after the time,
    // the block before it, and the block after it, whose prevRandao is the value.
    public record EthereumResult(DateTimeOffset Time, EthereumHeader Previous, EthereumHeader Block,
                                 EthereumHeader Next, string[] Providers)
    {
        public string Value => Next.PrevRandao;
    }

    // Gets the Ethereum RANDAO value for a given time, and checks it.
    //
    // Ethereum's RANDAO value is mixed with a contribution from every block's
    // proposer. Block times are fixed by the protocol (one slot every 12
    // seconds), so unlike Bitcoin's they can't be chosen by whoever makes
    // the block.
    //
    // The rule: take the first block whose time is at or after the given
    // time, and use the RANDAO value just after it, which includes its
    // proposer's contribution. That value is recorded in the next block, as
    // its prevRandao. It can't be known before that first block exists.
    // (Its proposer can work it out a few seconds early, and could refuse to
    // publish the block, at the cost of its reward. The value would then
    // come from the next block instead: one chance to choose between two
    // values. See the readme.)
    //
    // The value is used only once the next block is finalized: Ethereum's
    // validators have then committed to it, and it can't be replaced without
    // a third of all staked ether being destroyed. Until then, the draw waits.
    //
    // Checks: each of the three headers hashes to its block hash, they link
    // in a chain, the first block is the first at or after the time, the
    // next block is finalized, and two independent providers give the same
    // three blocks. This program doesn't check validators' signatures; the
    // two providers stand in for that.
    public class Ethereum
    {
        public static readonly string[] DefaultProviders =
        {
            "https://ethereum-rpc.publicnode.com",
            "https://eth-pokt.nodies.app",
        };

        readonly HttpClient http;
        readonly string[] providers;
        readonly TimeSpan retryDelay = TimeSpan.FromSeconds(2);

        // retryDelay: how long to wait before asking again when a provider says
        // it's asked too often. Tests make it short.
        public Ethereum(HttpClient http, TimeSpan retryDelay, params string[] providers) : this(http, providers)
        {
            this.retryDelay = retryDelay;
        }

        public Ethereum(HttpClient http, params string[] providers)
        {
            this.http = http;
            this.providers = providers == null || providers.Length == 0 ? DefaultProviders : providers;
            if (this.providers.Length != 2)
                throw new ArgumentException("Ethereum needs two providers.");
        }

        public async Task<EthereumResult> GetAtOrAfterAsync(DateTimeOffset time)
        {
            long t = (time.ToUnixTimeMilliseconds() + 999) / 1000;
            string first = providers[0], second = providers[1];

            var finalized = await BlockAsync(first, "finalized");
            if (finalized.Timestamp <= t)
                throw new SeedSourceException($"Ethereum hasn't finalized the blocks after {Utc(t)} yet "
                    + $"(finalized up to {Utc(finalized.Timestamp)}). Finality takes about 15 minutes.");

            // Find the first block at or after the time. Slots are 12 seconds,
            // so start from an estimate a little early, then search.
            long high = finalized.Number;
            long low = Math.Max(0, high - (finalized.Timestamp - t) / 12 - 64);
            if ((await BlockAsync(first, low)).Timestamp >= t)
                low = 0;
            while (low + 1 < high) // ts(low) < t <= ts(high)
            {
                long middle = low + (high - low) / 2;
                if ((await BlockAsync(first, middle)).Timestamp >= t)
                    high = middle;
                else
                    low = middle;
            }
            long number = high;
            if (number + 1 > finalized.Number)
                throw new SeedSourceException($"Ethereum block {number} is the first at or after {Utc(t)}, but the block "
                    + "after it isn't finalized yet. Finality takes about 15 minutes.");

            var previous = await BlockAsync(first, number - 1);
            var block = await BlockAsync(first, number);
            var next = await BlockAsync(first, number + 1);
            foreach (var h in new[] { previous, block, next })
                if (h.ComputeHash() != h.GivenHash)
                    throw new SeedSourceException($"Ethereum block {h.Number}'s fields don't give its hash.");
            if (block.ParentHash != previous.GivenHash || next.ParentHash != block.GivenHash)
                throw new SeedSourceException($"Ethereum blocks {number - 1} to {number + 1} don't link in a chain.");
            if (previous.Timestamp >= t || block.Timestamp < t)
                throw new SeedSourceException($"Ethereum block {number} isn't the first at or after {Utc(t)}.");

            var otherFinalized = await BlockAsync(second, "finalized");
            if (otherFinalized.Number < next.Number)
                throw new SeedSourceException($"{Host(second)} hasn't finalized Ethereum block {next.Number} yet.");
            foreach (var h in new[] { previous, block, next })
            {
                var other = await BlockAsync(second, h.Number);
                if (other.GivenHash != h.GivenHash)
                    throw new SeedSourceException($"{Host(first)} and {Host(second)} disagree about Ethereum block {h.Number}.");
            }
            return new EthereumResult(time, previous, block, next, providers.Select(Host).ToArray());
        }

        Task<EthereumHeader> BlockAsync(string provider, long number) => BlockAsync(provider, "0x" + number.ToString("x"));

        async Task<EthereumHeader> BlockAsync(string provider, string tag)
        {
            string body = $"{{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"eth_getBlockByNumber\",\"params\":[\"{tag}\",false]}}";
            string json;
            try
            {
                // Public providers limit how often they can be asked. If told
                // to slow down, wait and try again, a few times.
                for (int attempt = 1; ; attempt++)
                {
                    using var response = await http.PostAsync(provider, new StringContent(body, Encoding.UTF8, "application/json"));
                    if ((int)response.StatusCode == 429 && attempt < 4)
                    {
                        await Task.Delay(retryDelay * attempt);
                        continue;
                    }
                    if (!response.IsSuccessStatusCode)
                        throw new SeedSourceException($"{Host(provider)} answered {(int)response.StatusCode} {response.ReasonPhrase}.");
                    json = await response.Content.ReadAsStringAsync();
                    break;
                }
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException)
            {
                throw new SeedSourceException($"Can't reach {Host(provider)}: {e.Message}");
            }
            try
            {
                using var d = JsonDocument.Parse(json);
                if (!d.RootElement.TryGetProperty("result", out var result) || result.ValueKind != JsonValueKind.Object)
                    throw new SeedSourceException($"{Host(provider)} has no Ethereum block {tag}.");
                return EthereumHeader.Parse(result);
            }
            catch (Exception e) when (e is JsonException || e is KeyNotFoundException || e is InvalidOperationException
                                      || e is FormatException)
            {
                throw new SeedSourceException($"{Host(provider)}'s reply isn't an Ethereum block: {e.Message}");
            }
        }

        static string Host(string url) => new Uri(url).Host;

        static string Utc(long seconds) =>
            DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
    }
}
