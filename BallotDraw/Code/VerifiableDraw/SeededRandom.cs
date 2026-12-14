using System;
using System.Security.Cryptography;

namespace BallotDrawRandNumGen.WebApi
{
    // Produces a repeatable stream of random numbers from a seed.
    //
    // Block k of the stream is SHA-256(seed + k), where k is a counter
    // (0, 1, 2, ...) written as 8 bytes, most significant byte first.
    // Each block gives 8 numbers of 32 bits, read most significant byte first.
    // Anyone can recompute the stream from the seed with any SHA-256 tool.
    public class SeededRandom
    {
        private readonly byte[] seed;
        private ulong counter = 0;
        private byte[] block = Array.Empty<byte>();
        private int offset = 0;

        public SeededRandom(byte[] seed)
        {
            if (seed == null || seed.Length == 0)
                throw new ArgumentException("A seed is required.", "seed");
            this.seed = (byte[])seed.Clone();
        }

        // Returns a random number from 0 to maxExclusive - 1, with every
        // value equally likely.
        public int GetInt32(int maxExclusive)
        {
            if (maxExclusive <= 0)
                throw new ArgumentOutOfRangeException("maxExclusive");

            // Taking a 32-bit number "mod maxExclusive" would favour small
            // values slightly, unless 2^32 divides evenly by maxExclusive.
            // So numbers at or above the largest multiple of maxExclusive
            // are thrown away and another is drawn.
            ulong range = (ulong)maxExclusive;
            ulong limit = (1UL << 32) - ((1UL << 32) % range);
            while (true)
            {
                ulong value = NextUInt32();
                if (value < limit)
                    return (int)(value % range);
            }
        }

        private uint NextUInt32()
        {
            if (offset == block.Length)
            {
                var input = new byte[seed.Length + 8];
                seed.CopyTo(input, 0);
                for (int i = 0; i < 8; i++)
                    input[seed.Length + i] = (byte)(counter >> (8 * (7 - i)));
                block = SHA256.HashData(input);
                counter++;
                offset = 0;
            }
            uint value = ((uint)block[offset] << 24) | ((uint)block[offset + 1] << 16)
                       | ((uint)block[offset + 2] << 8) | block[offset + 3];
            offset += 4;
            return value;
        }
    }
}
