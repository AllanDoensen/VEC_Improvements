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
    public record BitcoinBlockResult(DateTimeOffset RequestedTime, BitcoinHeader Block, long MedianTime,
                                     long PreviousMedianTime, int BlocksOnTop, List<BitcoinHeader> Headers,
                                     string[] Sources)
    {
        // The value to use as (part of) a draw seed: the block's hash, as
        // 64 lowercase hex digits, as usually shown.
        public string Value => Block.Hash;
    }

    // Gets the Bitcoin block for a given time, and checks it.
    //
    // The rule: use the first block whose median time is at or after the
    // given time. A block's median time is the middle one of the times in
    // it and the 10 blocks before it (Bitcoin's own "median time past").
    //
    // Why the median, not the block's own time: miners set a block's time
    // themselves, and Bitcoin accepts a time up to 2 hours ahead. So a miner
    // could make a block before the given time that claims a time after it.
    // Block times also don't always go up. The median time always does, and
    // can't reach the given time until most of the last 11 blocks claim to
    // be at or after it. The cost: the median runs about an hour behind
    // the clock, so the block comes about an hour after the given time.
    //
    // Checks, all of which must pass:
    //   - the block is the first whose median time is at or after the time,
    //     worked out from the headers themselves
    //   - every header used hashes to the hash given for it, links to the one
    //     before it, and meets its proof-of-work target, which must be
    //     realistic and change only where Bitcoin allows it to
    //   - enough blocks are on top of it (6 by default), so it won't be
    //     replaced
    //   - a second, independent provider gives the same blocks
    public class BitcoinBlock
    {
        public const string BlockstreamUrl = "https://blockstream.info/api";
        public const string MempoolUrl = "https://mempool.space/api";
        public const int DefaultBlocksOnTop = 6;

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

        public async Task<BitcoinBlockResult> GetBlockAtOrAfterAsync(DateTimeOffset time)
        {
            long t = time.ToUnixTimeSeconds();
            string first = providers[0];

            // Find the block: the lowest height whose median time is at or
            // after the time. This uses the provider's median times, but only
            // to find it; everything is checked from the headers below.
            int tip = await TipAsync(first);
            if (await MedianTimeAsync(first, tip) < t)
                throw new SeedSourceException($"No Bitcoin block has a median time at or after {Utc(t)} yet. "
                    + "(The median time runs about an hour behind the clock.)");
            int low = 11, high = tip;
            while (low < high)
            {
                int middle = low + (high - low) / 2;
                if (await MedianTimeAsync(first, middle) >= t)
                    high = middle;
                else
                    low = middle + 1;
            }
            int height = low;
            int top = height + blocksOnTop;
            if (tip < top)
                throw new SeedSourceException($"Block {height} is the one for {Utc(t)}, but it has only {tip - height} "
                    + $"blocks on top of it so far. Wait for {blocksOnTop}, about {(top - tip) * 10} more minutes.");

            // The headers from 11 blocks before it (for the median times) to
            // the last of the blocks on top of it.
            int bottom = height - 11;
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

            long median = MedianTime(headers, height);
            long previousMedian = MedianTime(headers, height - 1);
            if (median < t || previousMedian >= t)
                throw new SeedSourceException($"Block {height} isn't the first with a median time at or after {Utc(t)}: "
                    + $"its median time is {Utc(median)}, and the block before's is {Utc(previousMedian)}.");

            // The second provider must agree on every block from the one
            // before it to the top, and must have the same blocks on top.
            string second = providers[1];
            if (await TipAsync(second) < top)
                throw new SeedSourceException($"{Host(second)} doesn't have {blocksOnTop} blocks on top of block {height} yet.");
            var others = await HashesAsync(second, height - 1, top);
            foreach (int h in Enumerable.Range(height - 1, top - height + 2))
                if (others[h] != hashes[h])
                    throw new SeedSourceException($"{Host(first)} and {Host(second)} disagree about block {h}: "
                        + $"{hashes[h]} and {others[h]}.");

            return new BitcoinBlockResult(time, headers.Single(x => x.Height == height), median, previousMedian,
                blocksOnTop, headers, providers.Select(Host).ToArray());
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

        // The median of the times of a block and the 10 before it.
        public static long MedianTime(List<BitcoinHeader> headers, int height)
        {
            var times = headers.Where(h => h.Height > height - 11 && h.Height <= height).Select(h => (long)h.Time).ToList();
            if (times.Count != 11)
                throw new ArgumentException($"Need the 11 headers ending at block {height}.");
            times.Sort();
            return times[5];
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
        async Task<List<(int Height, string Hash, long MedianTime)>> PageAsync(string provider, int height)
        {
            string json = await GetAsync($"{provider}/blocks/{height}", $"{Host(provider)} has no block {height}.");
            try
            {
                using var document = JsonDocument.Parse(json);
                var page = document.RootElement.EnumerateArray()
                    .Select(b => (b.GetProperty("height").GetInt32(), b.GetProperty("id").GetString().ToLowerInvariant(),
                                  b.GetProperty("mediantime").GetInt64()))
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

        async Task<long> MedianTimeAsync(string provider, int height) => (await PageAsync(provider, height))[0].MedianTime;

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

        static string Utc(long seconds) =>
            DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
    }
}
