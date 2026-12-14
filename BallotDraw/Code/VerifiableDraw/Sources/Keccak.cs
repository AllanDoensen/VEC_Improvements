using System;
using System.Collections.Generic;
using System.Linq;

namespace VerifiableDraw.Sources
{
    // Keccak-256, the hash Ethereum uses. (It differs from the standard
    // SHA3-256 only in its padding byte, so .NET's SHA3 can't be used.)
    public static class Keccak
    {
        static readonly ulong[] RoundConstants =
        {
            0x0000000000000001, 0x0000000000008082, 0x800000000000808A, 0x8000000080008000,
            0x000000000000808B, 0x0000000080000001, 0x8000000080008081, 0x8000000000008009,
            0x000000000000008A, 0x0000000000000088, 0x0000000080008009, 0x000000008000000A,
            0x000000008000808B, 0x800000000000008B, 0x8000000000008089, 0x8000000000008003,
            0x8000000000008002, 0x8000000000000080, 0x000000000000800A, 0x800000008000000A,
            0x8000000080008081, 0x8000000000008080, 0x0000000080000001, 0x8000000080008008,
        };

        static readonly int[] Rotations =
            { 0, 1, 62, 28, 27, 36, 44, 6, 55, 20, 3, 10, 43, 25, 39, 41, 45, 15, 21, 8, 18, 2, 61, 56, 14 };

        public static byte[] Hash256(byte[] input)
        {
            const int rate = 136;
            var state = new ulong[25];
            var padded = new byte[(input.Length / rate + 1) * rate];
            input.CopyTo(padded, 0);
            padded[input.Length] ^= 0x01;
            padded[^1] ^= 0x80;
            for (int offset = 0; offset < padded.Length; offset += rate)
            {
                for (int i = 0; i < rate / 8; i++)
                    state[i] ^= BitConverter.ToUInt64(padded, offset + 8 * i);
                Permute(state);
            }
            var output = new byte[32];
            for (int i = 0; i < 4; i++)
                BitConverter.GetBytes(state[i]).CopyTo(output, 8 * i);
            return output;
        }

        static ulong Rotate(ulong x, int n) => n == 0 ? x : (x << n) | (x >> (64 - n));

        static void Permute(ulong[] a)
        {
            var c = new ulong[5];
            var b = new ulong[25];
            for (int round = 0; round < 24; round++)
            {
                for (int x = 0; x < 5; x++)
                    c[x] = a[x] ^ a[x + 5] ^ a[x + 10] ^ a[x + 15] ^ a[x + 20];
                for (int x = 0; x < 5; x++)
                {
                    ulong d = c[(x + 4) % 5] ^ Rotate(c[(x + 1) % 5], 1);
                    for (int y = 0; y < 25; y += 5)
                        a[y + x] ^= d;
                }
                for (int x = 0; x < 5; x++)
                    for (int y = 0; y < 5; y++)
                        b[y + 5 * ((2 * x + 3 * y) % 5)] = Rotate(a[x + 5 * y], Rotations[x + 5 * y]);
                for (int x = 0; x < 5; x++)
                    for (int y = 0; y < 5; y++)
                        a[x + 5 * y] = b[x + 5 * y] ^ (~b[(x + 1) % 5 + 5 * y] & b[(x + 2) % 5 + 5 * y]);
                a[0] ^= RoundConstants[round];
            }
        }
    }

    // Ethereum's RLP encoding, enough to rebuild a block header.
    public static class Rlp
    {
        public static byte[] Item(byte[] bytes) =>
            bytes.Length == 1 && bytes[0] < 0x80 ? bytes : Length(bytes.Length, 0x80).Concat(bytes).ToArray();

        public static byte[] List(IEnumerable<byte[]> items)
        {
            var body = items.SelectMany(x => x).ToArray();
            return Length(body.Length, 0xc0).Concat(body).ToArray();
        }

        static byte[] Length(int n, byte offset)
        {
            if (n < 56)
                return new[] { (byte)(offset + n) };
            var length = BitConverter.GetBytes(n).Reverse().SkipWhile(x => x == 0).ToArray();
            return new[] { (byte)(offset + 55 + length.Length) }.Concat(length).ToArray();
        }
    }
}
