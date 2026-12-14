using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;

namespace VerifiableDraw.Sources
{
    // A Bitcoin block header: the 80 bytes that the block's hash is made from.
    public class BitcoinHeader
    {
        public int Height { get; private set; }
        public byte[] Raw { get; private set; }
        public string Hash { get; private set; }          // as usually shown: hex, most significant byte first
        public string PreviousHash { get; private set; }  // the same
        public uint Time { get; private set; }            // seconds since 1970, set by the miner
        public uint Bits { get; private set; }            // the difficulty target, in compact form

        public static BitcoinHeader Parse(int height, string hex)
        {
            byte[] raw;
            try
            {
                raw = Convert.FromHexString(hex.Trim());
            }
            catch (FormatException)
            {
                throw new SeedSourceException($"The header given for block {height} isn't hexadecimal.");
            }
            if (raw.Length != 80)
                throw new SeedSourceException($"The header given for block {height} is {raw.Length} bytes, not 80.");
            return new BitcoinHeader
            {
                Height = height,
                Raw = raw,
                Hash = Shown(SHA256.HashData(SHA256.HashData(raw))),
                PreviousHash = Shown(raw[4..36]),
                Time = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(68)),
                Bits = BinaryPrimitives.ReadUInt32LittleEndian(raw.AsSpan(72)),
            };
        }

        // Bitcoin stores hashes least significant byte first, and shows them
        // the other way round.
        static string Shown(byte[] stored) => Convert.ToHexString(stored.Reverse().ToArray()).ToLowerInvariant();

        // The target the hash must not exceed, from the compact form: the top
        // byte is a length in bytes, the other three the leading digits.
        // Returns null if the compact form isn't valid.
        public static BigInteger? Target(uint bits)
        {
            int length = (int)(bits >> 24);
            uint digits = bits & 0x007fffff;
            if ((bits & 0x00800000) != 0 || digits == 0 || length < 3 || length > 32)
                return null;
            return new BigInteger(digits) << (8 * (length - 3));
        }

        public BigInteger HashNumber => BigInteger.Parse("0" + Hash, System.Globalization.NumberStyles.HexNumber);

        // The proof of work: the hash is at or below the target.
        public bool MeetsItsTarget => Target(Bits) is BigInteger t && HashNumber <= t;
    }

    // A block that passed every check, with the headers used to check it.
    public record BitcoinBlockResult(int Height, BitcoinHeader Block, int BlocksOnTop, List<BitcoinHeader> Headers,
                                     string[] Sources)
    {
        // The value to use as (part of) a draw seed: the block's hash, as
        // 64 lowercase hex digits, as usually shown.
        public string Value => Block.Hash;
    }

    // Gets the Bitcoin block at a given height (block number), and checks it.
    //
    // The rule: the height is fixed in advance, in the published input file,
    // before the block exists. Nothing about it depends on block time stamps,
    // which miners set themselves. The only way to influence the value is to
    // throw away a valid block at that height, giving up its reward.
    //
    // A block can occasionally be replaced soon after it's found (a chain
    // reorganisation). So the value is only used once more blocks are on top
    // of it (2 by default), and it's the block at that height in the chain as
    // it stands then, with both providers agreeing. Until then, the draw waits.
    //
    // Checks, all of which must pass:
    //   - every header used (the block before, the block, and the blocks on
    //     top) hashes to the hash given for it, links to the one before it,
    //     and meets its proof-of-work target, which must be realistic and
    //     change only where Bitcoin allows it to
    //   - enough blocks are on top of it
    //   - a second, independent provider gives the same blocks
    public class BitcoinBlock
    {
        public const string BlockstreamUrl = "https://blockstream.info/api";
        public const string MempoolUrl = "https://mempool.space/api";
        public const int DefaultBlocksOnTop = 2;

        // Headers must show at least a quarter of the work of block 900000
        // (June 2025, compact target 0x17023774). Real headers have far more;
        // faking even one at this level would cost about as much as mining a
        // real block.
        public static readonly BigInteger EasiestTarget = BitcoinHeader.Target(0x17023774).Value * 4;

        readonly HttpClient http;
        readonly string[] providers;
        readonly int blocksOnTop;

        // The two providers both use the Esplora interface. They must be run by
        // different people for the cross-check to mean anything.
        public BitcoinBlock(HttpClient http, string firstProvider = BlockstreamUrl, string secondProvider = MempoolUrl,
                            int blocksOnTop = DefaultBlocksOnTop)
        {
            this.http = http;
            providers = new[] { firstProvider.TrimEnd('/'), secondProvider.TrimEnd('/') };
            this.blocksOnTop = blocksOnTop;
        }

        // The height of the newest block, from the first provider.
        public Task<int> CurrentHeightAsync() => TipAsync(providers[0]);

        public async Task<BitcoinBlockResult> GetBlockAtHeightAsync(int height)
        {
            if (height < 1)
                throw new ArgumentOutOfRangeException(nameof(height));
            string first = providers[0], second = providers[1];
            int top = height + blocksOnTop;
            foreach (var provider in providers)
            {
                int tip = await TipAsync(provider);
                if (tip < height)
                    throw new SeedSourceException($"Block {height} hasn't been mined yet ({Host(provider)}'s newest block is {tip}). "
                        + $"Blocks come about every 10 minutes, so that's roughly {(height - tip) * 10} minutes away, "
                        + $"then {blocksOnTop} more on top.");
                if (tip < top)
                    throw new SeedSourceException($"Block {height} has only {tip - height} block{(tip - height == 1 ? "" : "s")} "
                        + $"on top of it at {Host(provider)} so far. Wait for {blocksOnTop}, about {(top - tip) * 10} more minutes.");
            }

            // The headers from the block before it to the last of the blocks on top.
            int bottom = height - 1;
            var hashes = await HashesAsync(first, bottom, top);
            var headers = new List<BitcoinHeader>();
            foreach (int h in Enumerable.Range(bottom, top - bottom + 1))
            {
                var header = BitcoinHeader.Parse(h, await GetAsync($"{first}/block/{hashes[h]}/header",
                    $"{Host(first)} has no header for block {h}."));
                if (header.Hash != hashes[h])
                    throw new SeedSourceException($"The header {Host(first)} gave for block {h} doesn't match its hash.");
                headers.Add(header);
            }
            CheckChain(headers);

            // The second provider must agree on every one of these blocks.
            var others = await HashesAsync(second, bottom, top);
            foreach (int h in Enumerable.Range(bottom, top - bottom + 1))
                if (others[h] != hashes[h])
                    throw new SeedSourceException($"{Host(first)} and {Host(second)} disagree about block {h}: "
                        + $"{hashes[h]} and {others[h]}.");

            return new BitcoinBlockResult(height, headers.Single(x => x.Height == height), blocksOnTop, headers,
                providers.Select(Host).ToArray());
        }

        // Each header must link to the one before, meet its target, have a
        // realistic target, and keep the same target except where Bitcoin
        // resets it (every 2016 blocks, by at most 4 times either way).
        public static void CheckChain(List<BitcoinHeader> headers)
        {
            for (int i = 0; i < headers.Count; i++)
            {
                var header = headers[i];
                if (BitcoinHeader.Target(header.Bits) is not BigInteger target)
                    throw new SeedSourceException($"Block {header.Height} has an invalid target.");
                if (target > EasiestTarget)
                    throw new SeedSourceException($"Block {header.Height} has far too easy a target for a real Bitcoin block.");
                if (!header.MeetsItsTarget)
                    throw new SeedSourceException($"Block {header.Height} doesn't meet its proof-of-work target.");
                if (i == 0)
                    continue;
                var previous = headers[i - 1];
                if (header.Height != previous.Height + 1 || header.PreviousHash != previous.Hash)
                    throw new SeedSourceException($"Block {header.Height} doesn't link to block {previous.Height}.");
                if (header.Height % 2016 != 0 && header.Bits != previous.Bits)
                    throw new SeedSourceException($"Block {header.Height}'s target changed where Bitcoin doesn't allow it.");
                var previousTarget = BitcoinHeader.Target(previous.Bits).Value;
                if (target > previousTarget * 4 || target * 4 < previousTarget)
                    throw new SeedSourceException($"Block {header.Height}'s target changed by more than Bitcoin allows.");
            }
        }

        async Task<int> TipAsync(string provider)
        {
            string text = await GetAsync($"{provider}/blocks/tip/height", $"{Host(provider)} didn't give its latest block.");
            if (!int.TryParse(text.Trim(), out int tip))
                throw new SeedSourceException($"{Host(provider)} gave \"{text}\" as its latest block's height.");
            return tip;
        }

        // One page of blocks from the provider: the block at the height, then
        // the ones before it, newest first.
        async Task<List<(int Height, string Hash)>> PageAsync(string provider, int height)
        {
            string json = await GetAsync($"{provider}/blocks/{height}", $"{Host(provider)} has no block {height}.");
            try
            {
                using var document = JsonDocument.Parse(json);
                var page = document.RootElement.EnumerateArray()
                    .Select(b => (b.GetProperty("height").GetInt32(), b.GetProperty("id").GetString().ToLowerInvariant()))
                    .ToList();
                if (page.Count == 0 || page[0].Item1 != height)
                    throw new SeedSourceException($"{Host(provider)} didn't give block {height} when asked for it.");
                return page;
            }
            catch (Exception e) when (e is JsonException || e is KeyNotFoundException || e is InvalidOperationException)
            {
                throw new SeedSourceException($"{Host(provider)}'s reply isn't a list of blocks: {e.Message}");
            }
        }

        // The hashes the provider gives for each height from bottom to top.
        async Task<Dictionary<int, string>> HashesAsync(string provider, int bottom, int top)
        {
            var hashes = new Dictionary<int, string>();
            for (int h = top; h >= bottom; h -= 10)
                foreach (var block in await PageAsync(provider, h))
                    if (block.Height >= bottom && block.Height <= top)
                        hashes[block.Height] = block.Hash;
            if (hashes.Count != top - bottom + 1)
                throw new SeedSourceException($"{Host(provider)} didn't give every block from {bottom} to {top}.");
            return hashes;
        }

        async Task<string> GetAsync(string url, string notFoundMessage)
        {
            HttpResponseMessage response;
            try
            {
                response = await http.GetAsync(url);
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException)
            {
                throw new SeedSourceException($"Can't reach {Host(url)} ({url}): {e.Message}");
            }
            using (response)
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                    throw new SeedSourceException(notFoundMessage);
                if (!response.IsSuccessStatusCode)
                    throw new SeedSourceException($"{Host(url)} answered {(int)response.StatusCode} {response.ReasonPhrase} for {url}.");
                return await response.Content.ReadAsStringAsync();
            }
        }

        static string Host(string url) => new Uri(url).Host;
    }
}
