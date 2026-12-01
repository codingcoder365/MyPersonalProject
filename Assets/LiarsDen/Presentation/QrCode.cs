using System;
using System.Collections.Generic;
using System.Text;

namespace LiarsDen.Presentation
{
    /// <summary>A finished QR symbol. <c>Dark[y, x]</c> is true for a dark module. No quiet zone included.</summary>
    public sealed class QrMatrix
    {
        public readonly int Version, Size, Mask;
        public readonly bool[,] Dark;

        internal QrMatrix(int version, int mask, bool[,] dark)
        {
            Version = version;
            Mask = mask;
            Size = dark.GetLength(0);
            Dark = dark;
        }
    }

    /// <summary>
    /// Minimal QR Code Model 2 encoder (ISO/IEC 18004): byte mode, error-correction level M, versions 1–10
    /// (up to 213 bytes, plenty for "http://192.168.x.y:3000/?code=ABCD"). The lowest-penalty mask is chosen.
    /// Pure C#, no Unity types, so it can be tested outside the editor. Own implementation, no third-party code.
    /// </summary>
    public static class QrCode
    {
        const int MaxVersion = 10;
        const int FormatEcLevelM = 0; // format-info bits for level M (L=1, M=0, Q=3, H=2)
        // Level M, indexed by version (index 0 unused).
        static readonly int[] EccPerBlock = { -1, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26 };
        static readonly int[] NumBlocks = { -1, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5 };

        /// <summary>Encode UTF-8 text. Throws <see cref="ArgumentException"/> if it doesn't fit in version 10-M.</summary>
        public static QrMatrix Encode(string text)
        {
            byte[] data = Encoding.UTF8.GetBytes(text ?? "");
            int version = 1;
            for (; version <= MaxVersion; version++)
            {
                int capacityBits = DataCodewords(version) * 8;
                if (4 + CountBits(version) + data.Length * 8 <= capacityBits) break;
            }
            if (version > MaxVersion) throw new ArgumentException("Text too long for a version-10 QR code: " + data.Length + " bytes");

            // Data bit stream: byte mode, length, payload, terminator, byte align, pad bytes.
            var bits = new List<bool>();
            Append(bits, 0x4, 4);
            Append(bits, data.Length, CountBits(version));
            foreach (byte b in data) Append(bits, b, 8);
            int capacity = DataCodewords(version) * 8;
            Append(bits, 0, Math.Min(4, capacity - bits.Count));
            Append(bits, 0, (8 - bits.Count % 8) % 8);
            for (int pad = 0xEC; bits.Count < capacity; pad ^= 0xEC ^ 0x11) Append(bits, pad, 8);
            var codewords = new byte[bits.Count / 8];
            for (int i = 0; i < bits.Count; i++) if (bits[i]) codewords[i >> 3] |= (byte)(0x80 >> (i & 7));

            byte[] all = AddEccAndInterleave(codewords, version);

            int size = version * 4 + 17;
            var dark = new bool[size, size];
            var function = new bool[size, size];
            DrawFunctionPatterns(dark, function, version);
            DrawCodewords(dark, function, all);

            // Try every mask; keep the one with the lowest penalty.
            int bestMask = 0, bestPenalty = int.MaxValue;
            for (int m = 0; m < 8; m++)
            {
                ApplyMask(dark, function, m);
                DrawFormatBits(dark, function, m);
                int p = Penalty(dark);
                if (p < bestPenalty) { bestPenalty = p; bestMask = m; }
                ApplyMask(dark, function, m); // undo (XOR)
            }
            ApplyMask(dark, function, bestMask);
            DrawFormatBits(dark, function, bestMask);
            return new QrMatrix(version, bestMask, dark);
        }

        // ---------- sizes ----------

        static int CountBits(int version) => version <= 9 ? 8 : 16;

        /// <summary>Total codewords (data + ECC) for a version.</summary>
        internal static int RawCodewords(int version)
        {
            int result = (16 * version + 128) * version + 64;
            if (version >= 2)
            {
                int numAlign = version / 7 + 2;
                result -= (25 * numAlign - 10) * numAlign - 55;
                if (version >= 7) result -= 36;
            }
            return result / 8;
        }

        internal static int DataCodewords(int version) => RawCodewords(version) - EccPerBlock[version] * NumBlocks[version];

        static void Append(List<bool> bits, int value, int length)
        {
            for (int i = length - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0);
        }

        // ---------- error correction ----------

        static byte[] AddEccAndInterleave(byte[] data, int version)
        {
            int numBlocks = NumBlocks[version], eccLen = EccPerBlock[version], raw = RawCodewords(version);
            int numShort = numBlocks - raw % numBlocks;
            int shortLen = raw / numBlocks;
            var blocks = new List<byte[]>();
            byte[] divisor = RsDivisor(eccLen);
            for (int i = 0, k = 0; i < numBlocks; i++)
            {
                int dataLen = shortLen - eccLen + (i < numShort ? 0 : 1);
                var dat = new byte[dataLen];
                Array.Copy(data, k, dat, 0, dataLen);
                k += dataLen;
                byte[] ecc = RsRemainder(dat, divisor);
                // Store as [data (short blocks padded by one slot), ecc] for easy interleaving.
                var block = new byte[shortLen + 1];
                Array.Copy(dat, 0, block, 0, dataLen);
                Array.Copy(ecc, 0, block, shortLen + 1 - eccLen, eccLen);
                blocks.Add(block);
            }
            var result = new List<byte>(raw);
            for (int i = 0; i < shortLen + 1; i++)
                for (int j = 0; j < numBlocks; j++)
                    if (i != shortLen - eccLen || j >= numShort) // skip the padding slot of short blocks
                        result.Add(blocks[j][i]);
            return result.ToArray();
        }

        /// <summary>Reed–Solomon generator polynomial (without the leading 1) of the given degree over GF(256)/0x11D.</summary>
        internal static byte[] RsDivisor(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = Mul(result[j], root);
                    if (j + 1 < degree) result[j] ^= result[j + 1];
                }
                root = Mul(root, 0x02);
            }
            return result;
        }

        internal static byte[] RsRemainder(byte[] data, byte[] divisor)
        {
            var result = new byte[divisor.Length];
            foreach (byte b in data)
            {
                int factor = b ^ result[0];
                Array.Copy(result, 1, result, 0, result.Length - 1);
                result[result.Length - 1] = 0;
                for (int i = 0; i < result.Length; i++) result[i] ^= Mul(divisor[i], factor);
            }
            return result;
        }

        internal static byte Mul(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ ((z >> 7) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        // ---------- layout ----------

        internal static int[] AlignmentPositions(int version)
        {
            if (version == 1) return new int[0];
            int numAlign = version / 7 + 2;
            int step = (version * 8 + numAlign * 3 + 5) / (numAlign * 4 - 4) * 2;
            var result = new int[numAlign];
            result[0] = 6;
            for (int i = numAlign - 1, pos = version * 4 + 17 - 7; i >= 1; i--, pos -= step) result[i] = pos;
            return result;
        }

        static void Set(bool[,] dark, bool[,] function, int x, int y, bool isDark)
        {
            dark[y, x] = isDark;
            function[y, x] = true;
        }

        static void DrawFunctionPatterns(bool[,] dark, bool[,] function, int version)
        {
            int size = dark.GetLength(0);
            for (int i = 0; i < size; i++)
            {
                Set(dark, function, 6, i, i % 2 == 0); // timing
                Set(dark, function, i, 6, i % 2 == 0);
            }
            DrawFinder(dark, function, 3, 3);
            DrawFinder(dark, function, size - 4, 3);
            DrawFinder(dark, function, 3, size - 4);
            int[] align = AlignmentPositions(version);
            for (int i = 0; i < align.Length; i++)
                for (int j = 0; j < align.Length; j++)
                {
                    bool overlapsFinder = (i == 0 && j == 0) || (i == 0 && j == align.Length - 1) || (i == align.Length - 1 && j == 0);
                    if (!overlapsFinder) DrawAlignment(dark, function, align[i], align[j]);
                }
            DrawFormatBits(dark, function, 0); // reserve the area; redrawn with the real mask later
            if (version >= 7) DrawVersion(dark, function, version);
        }

        static void DrawFinder(bool[,] dark, bool[,] function, int cx, int cy)
        {
            int size = dark.GetLength(0);
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int dist = Math.Max(Math.Abs(dx), Math.Abs(dy));
                    int x = cx + dx, y = cy + dy;
                    if (x >= 0 && x < size && y >= 0 && y < size) Set(dark, function, x, y, dist != 2 && dist != 4);
                }
        }

        static void DrawAlignment(bool[,] dark, bool[,] function, int cx, int cy)
        {
            for (int dy = -2; dy <= 2; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    Set(dark, function, cx + dx, cy + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
        }

        /// <summary>15-bit format info (EC level M + mask), BCH-protected and XOR-masked.</summary>
        internal static int FormatBits(int ecFormat, int mask)
        {
            int data = ecFormat << 3 | mask;
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ ((rem >> 9) * 0x537);
            return (data << 10 | rem) ^ 0x5412;
        }

        internal static int VersionBits(int version)
        {
            int rem = version;
            for (int i = 0; i < 12; i++) rem = (rem << 1) ^ ((rem >> 11) * 0x1F25);
            return version << 12 | rem;
        }

        static bool Bit(int x, int i) => ((x >> i) & 1) != 0;

        static void DrawFormatBits(bool[,] dark, bool[,] function, int mask)
        {
            int size = dark.GetLength(0);
            int bits = FormatBits(FormatEcLevelM, mask);
            for (int i = 0; i <= 5; i++) Set(dark, function, 8, i, Bit(bits, i));
            Set(dark, function, 8, 7, Bit(bits, 6));
            Set(dark, function, 8, 8, Bit(bits, 7));
            Set(dark, function, 7, 8, Bit(bits, 8));
            for (int i = 9; i < 15; i++) Set(dark, function, 14 - i, 8, Bit(bits, i));
            for (int i = 0; i < 8; i++) Set(dark, function, size - 1 - i, 8, Bit(bits, i));
            for (int i = 8; i < 15; i++) Set(dark, function, 8, size - 15 + i, Bit(bits, i));
            Set(dark, function, 8, size - 8, true); // the always-dark module
        }

        static void DrawVersion(bool[,] dark, bool[,] function, int version)
        {
            int size = dark.GetLength(0);
            int bits = VersionBits(version);
            for (int i = 0; i < 18; i++)
            {
                bool bit = Bit(bits, i);
                int a = size - 11 + i % 3, b = i / 3;
                Set(dark, function, a, b, bit);
                Set(dark, function, b, a, bit);
            }
        }

        /// <summary>Zigzag placement: two-column strips from the right, alternating up and down, skipping column 6.</summary>
        static void DrawCodewords(bool[,] dark, bool[,] function, byte[] data)
        {
            int size = dark.GetLength(0), i = 0;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < size; vert++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool upward = ((right + 1) & 2) == 0;
                        int y = upward ? size - 1 - vert : vert;
                        if (!function[y, x] && i < data.Length * 8)
                        {
                            dark[y, x] = ((data[i >> 3] >> (7 - (i & 7))) & 1) != 0;
                            i++;
                        }
                    }
            }
        }

        internal static bool MaskBit(int mask, int x, int y)
        {
            switch (mask)
            {
                case 0: return (x + y) % 2 == 0;
                case 1: return y % 2 == 0;
                case 2: return x % 3 == 0;
                case 3: return (x + y) % 3 == 0;
                case 4: return (x / 3 + y / 2) % 2 == 0;
                case 5: return x * y % 2 + x * y % 3 == 0;
                case 6: return (x * y % 2 + x * y % 3) % 2 == 0;
                default: return ((x + y) % 2 + x * y % 3) % 2 == 0;
            }
        }

        static void ApplyMask(bool[,] dark, bool[,] function, int mask)
        {
            int size = dark.GetLength(0);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    if (!function[y, x] && MaskBit(mask, x, y)) dark[y, x] = !dark[y, x];
        }

        // ---------- mask penalty (ISO 18004 section 7.8.3) ----------

        internal static int Penalty(bool[,] dark)
        {
            int size = dark.GetLength(0), result = 0;
            for (int pass = 0; pass < 2; pass++) // rows, then columns
                for (int a = 0; a < size; a++)
                {
                    int run = 1;
                    for (int b = 1; b < size; b++)
                    {
                        bool cur = pass == 0 ? dark[a, b] : dark[b, a];
                        bool prev = pass == 0 ? dark[a, b - 1] : dark[b - 1, a];
                        if (cur == prev) run++;
                        else
                        {
                            if (run >= 5) result += 3 + run - 5;
                            run = 1;
                        }
                    }
                    if (run >= 5) result += 3 + run - 5;
                    // Finder-like 1:1:3:1:1 with four light modules on either side.
                    for (int b = 0; b + 11 <= size; b++)
                        if (FinderLike(dark, pass, a, b)) result += 40;
                }
            for (int y = 0; y + 1 < size; y++)
                for (int x = 0; x + 1 < size; x++)
                {
                    bool c = dark[y, x];
                    if (c == dark[y, x + 1] && c == dark[y + 1, x] && c == dark[y + 1, x + 1]) result += 3;
                }
            int darkCount = 0;
            foreach (bool d in dark) if (d) darkCount++;
            int total = size * size;
            int k = (Math.Abs(darkCount * 20 - total * 10) + total - 1) / total - 1;
            return result + Math.Max(0, k) * 10;
        }

        static readonly bool[] PatternA = { true, false, true, true, true, false, true, false, false, false, false };
        static readonly bool[] PatternB = { false, false, false, false, true, false, true, true, true, false, true };

        static bool FinderLike(bool[,] dark, int pass, int a, int start)
        {
            bool matchA = true, matchB = true;
            for (int i = 0; i < 11; i++)
            {
                bool v = pass == 0 ? dark[a, start + i] : dark[start + i, a];
                if (v != PatternA[i]) matchA = false;
                if (v != PatternB[i]) matchB = false;
                if (!matchA && !matchB) return false;
            }
            return matchA || matchB;
        }
    }
}
