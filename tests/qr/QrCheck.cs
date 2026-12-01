// Standalone verification for Assets/LiarsDen/Presentation/QrCode.cs (not shipped; compiled together with it).
// Known-answer tests from published QR tables, plus an independent decoder that re-reads every symbol.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using LiarsDen.Presentation;

static class QrCheck
{
    static int failures;

    static void Check(bool ok, string what)
    {
        if (!ok) { failures++; Console.WriteLine("FAIL: " + what); }
    }

    static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : ".";

        // 1. Reed-Solomon: the textbook "HELLO WORLD" 1-M data codewords and their 10 EC codewords.
        byte[] data = { 32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17 };
        byte[] expectEcc = { 196, 35, 39, 119, 235, 215, 231, 226, 93, 23 };
        var ecc = QrCode.RsRemainder(data, QrCode.RsDivisor(10));
        Check(string.Join(",", ecc) == string.Join(",", expectEcc), "RS HELLO WORLD 1-M got " + string.Join(",", ecc));

        // 2. Format information strings (published table), level L (indicator 1) and M (indicator 0), masks 0-7.
        string[] l = { "111011111000100", "111001011110011", "111110110101010", "111100010011101", "110011000101111", "110001100011000", "110110001000001", "110100101110110" };
        string[] m = { "101010000010010", "101000100100101", "101111001111100", "101101101001011", "100010111111001", "100000011001110", "100111110010111", "100101010100000" };
        for (int i = 0; i < 8; i++)
        {
            Check(Bin(QrCode.FormatBits(1, i), 15) == l[i], "format L-" + i);
            Check(Bin(QrCode.FormatBits(0, i), 15) == m[i], "format M-" + i);
        }

        // 3. Version information (published table).
        var versionInfo = new Dictionary<int, int> { { 7, 0x07C94 }, { 8, 0x085BC }, { 9, 0x09A99 }, { 10, 0x0A4D3 } };
        foreach (var kv in versionInfo) Check(QrCode.VersionBits(kv.Key) == kv.Value, "version info " + kv.Key);

        // 4. Codeword counts and alignment positions (spec tables).
        int[] raw = { 0, 26, 44, 70, 100, 134, 172, 196, 242, 292, 346 };
        int[] dataM = { 0, 16, 28, 44, 64, 86, 108, 124, 154, 182, 216 };
        for (int v = 1; v <= 10; v++)
        {
            Check(QrCode.RawCodewords(v) == raw[v], "raw codewords v" + v);
            Check(QrCode.DataCodewords(v) == dataM[v], "data codewords M v" + v);
            Check(string.Join(",", QrCode.AlignmentPositions(v)) == string.Join(",", AlignTable[v]), "alignment v" + v);
        }

        // 5. Round trips through the independent decoder, across lengths that hit versions 1-10.
        var rng = new Random(7);
        var samples = new List<string>
        {
            "http://192.168.1.20:3000/?code=ABCD", "http://10.0.0.5:3001/?code=WXYZ", "HELLO WORLD", "", "a",
            "https://example.com/" + new string('x', 150), "Racket ünïcödé 😈",
        };
        for (int n = 0; n < 60; n++)
        {
            int len = rng.Next(1, 200);
            var sb = new StringBuilder();
            for (int i = 0; i < len; i++) sb.Append((char)rng.Next(32, 127));
            samples.Add(sb.ToString());
        }
        var versionsSeen = new HashSet<int>();
        foreach (var s in samples)
        {
            QrMatrix q;
            try { q = QrCode.Encode(s); }
            catch (ArgumentException) { Check(Encoding.UTF8.GetByteCount(s) > 213, "unexpected overflow for " + s.Length); continue; }
            versionsSeen.Add(q.Version);
            string decoded = Decode(q, out string problem);
            Check(decoded == s, "round trip v" + q.Version + " mask " + q.Mask + " (" + problem + ") for: " + Trim(s));
        }
        Check(versionsSeen.Count >= 8, "versions exercised: " + string.Join(",", versionsSeen));

        // 6. Scannable samples for a real phone camera.
        foreach (var pair in new[] { ("qr-example-lan.png", "http://192.168.1.20:3000/?code=ABCD"), ("qr-hello.png", "Hello from The Racket") })
            WritePng(Path.Combine(outDir, pair.Item1), QrCode.Encode(pair.Item2), 12);
        if (args.Length > 1) WritePng(Path.Combine(outDir, "qr-this-pc.png"), QrCode.Encode(args[1]), 12);

        Console.WriteLine(failures == 0 ? "ALL QR CHECKS PASSED (" + samples.Count + " round trips, versions " + string.Join(",", versionsSeen) + ")" : failures + " FAILURES");
        return failures == 0 ? 0 : 1;
    }

    static string Trim(string s) => s.Length > 40 ? s.Substring(0, 40) + "…" : s;
    static string Bin(int v, int n) { var c = new char[n]; for (int i = 0; i < n; i++) c[i] = ((v >> (n - 1 - i)) & 1) != 0 ? '1' : '0'; return new string(c); }

    // ---------------- independent decoder (own tables; does not call the encoder's layout code) ----------------

    static readonly int[][] AlignTable =
    {
        new int[0], new int[0], new[] { 6, 18 }, new[] { 6, 22 }, new[] { 6, 26 }, new[] { 6, 30 }, new[] { 6, 34 },
        new[] { 6, 22, 38 }, new[] { 6, 24, 42 }, new[] { 6, 26, 46 }, new[] { 6, 28, 50 },
    };
    static readonly int[] EccM = { 0, 10, 16, 26, 18, 24, 16, 18, 22, 22, 26 };
    static readonly int[] BlocksM = { 0, 1, 1, 1, 2, 2, 4, 4, 4, 5, 5 };
    static readonly int[] RawTable = { 0, 26, 44, 70, 100, 134, 172, 196, 242, 292, 346 };

    static string Decode(QrMatrix q, out string problem)
    {
        problem = "";
        var d = q.Dark;
        int size = q.Size, version = (size - 17) / 4;
        // Finder pattern sanity (top-left).
        for (int y = 0; y < 7; y++)
            for (int x = 0; x < 7; x++)
            {
                int ring = Math.Max(Math.Abs(x - 3), Math.Abs(y - 3));
                if (d[y, x] != (ring != 2)) { problem = "finder"; return null; }
            }
        // Format info, both copies (bit 14 = MSB).
        int f1 = 0, f2 = 0;
        int[][] copy1 = { new[] { 8, 0 }, new[] { 8, 1 }, new[] { 8, 2 }, new[] { 8, 3 }, new[] { 8, 4 }, new[] { 8, 5 }, new[] { 8, 7 }, new[] { 8, 8 },
            new[] { 7, 8 }, new[] { 5, 8 }, new[] { 4, 8 }, new[] { 3, 8 }, new[] { 2, 8 }, new[] { 1, 8 }, new[] { 0, 8 } };
        for (int i = 0; i < 15; i++) if (d[copy1[i][1], copy1[i][0]]) f1 |= 1 << i;
        for (int i = 0; i < 8; i++) if (d[8, size - 1 - i]) f2 |= 1 << i;
        for (int i = 8; i < 15; i++) if (d[size - 15 + i, 8]) f2 |= 1 << i;
        if (f1 != f2) { problem = "format copies differ"; return null; }
        if (!d[size - 8, 8]) { problem = "dark module"; return null; }
        int fmt = f1 ^ 0x5412;
        int ecIndicator = fmt >> 13, mask = (fmt >> 10) & 7;
        if (ecIndicator != 0) { problem = "not level M"; return null; }

        // Function-module map from the spec regions.
        var func = new bool[size, size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                bool f = x == 6 || y == 6
                         || (x <= 8 && y <= 8) || (x >= size - 8 && y <= 8) || (x <= 8 && y >= size - 8);
                if (version >= 7 && ((x >= size - 11 && x < size - 8 && y < 6) || (y >= size - 11 && y < size - 8 && x < 6))) f = true;
                func[y, x] = f;
            }
        var al = AlignTable[version];
        foreach (int cy in al)
            foreach (int cx in al)
            {
                if ((cx == 6 && cy == 6) || (cx == 6 && cy == al[al.Length - 1]) || (cx == al[al.Length - 1] && cy == 6)) continue;
                for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) func[cy + dy, cx + dx] = true;
            }

        // Read in zigzag from the bottom-right, unmasking.
        var bits = new List<bool>();
        bool up = true;
        for (int col = size - 1; col > 0; col -= 2)
        {
            if (col == 6) col = 5;
            for (int k = 0; k < size; k++)
            {
                int y = up ? size - 1 - k : k;
                for (int c = 0; c < 2; c++)
                {
                    int x = col - c;
                    if (!func[y, x]) bits.Add(d[y, x] ^ Mask(mask, x, y));
                }
            }
            up = !up;
        }
        int total = RawTable[version];
        if (bits.Count < total * 8) { problem = "too few modules " + bits.Count; return null; }
        var cw = new byte[total];
        for (int i = 0; i < total * 8; i++) if (bits[i]) cw[i / 8] |= (byte)(0x80 >> (i % 8));

        // De-interleave and verify every block's RS syndromes.
        int nb = BlocksM[version], ec = EccM[version], shortLen = total / nb, numLong = total % nb;
        var blocks = new List<List<byte>>();
        var dlen = new int[nb];
        for (int b = 0; b < nb; b++) { blocks.Add(new List<byte>()); dlen[b] = shortLen - ec + (b >= nb - numLong ? 1 : 0); }
        int p = 0;
        for (int i = 0; i < shortLen - ec + 1; i++) for (int b = 0; b < nb; b++) if (i < dlen[b]) blocks[b].Add(cw[p++]);
        var payload = new List<byte>();
        foreach (var blk in blocks) payload.AddRange(blk);
        for (int i = 0; i < ec; i++) for (int b = 0; b < nb; b++) blocks[b].Add(cw[p++]);
        foreach (var blk in blocks)
            for (int j = 0; j < ec; j++)
            {
                int s = 0, a = Exp[j];
                foreach (byte c in blk) s = GMul(s, a) ^ c;
                if (s != 0) { problem = "RS syndrome"; return null; }
            }

        // Parse byte mode.
        int bitPos = 0;
        int Read(int n) { int v = 0; for (int i = 0; i < n; i++, bitPos++) v = v << 1 | ((payload[bitPos / 8] >> (7 - bitPos % 8)) & 1); return v; }
        if (Read(4) != 4) { problem = "mode"; return null; }
        int count = Read(version <= 9 ? 8 : 16);
        var bytes = new byte[count];
        for (int i = 0; i < count; i++) bytes[i] = (byte)Read(8);
        return Encoding.UTF8.GetString(bytes);
    }

    static bool Mask(int m, int x, int y)
    {
        int r = y, c = x; // spec writes i = row, j = column
        switch (m)
        {
            case 0: return (r + c) % 2 == 0;
            case 1: return r % 2 == 0;
            case 2: return c % 3 == 0;
            case 3: return (r + c) % 3 == 0;
            case 4: return (r / 2 + c / 3) % 2 == 0;
            case 5: return (r * c) % 2 + (r * c) % 3 == 0;
            case 6: return ((r * c) % 2 + (r * c) % 3) % 2 == 0;
            default: return ((r + c) % 2 + (r * c) % 3) % 2 == 0;
        }
    }

    // GF(256) via log tables (a different implementation from the encoder's shift-and-add multiply).
    static readonly int[] Exp = new int[512], Log = new int[256];
    static QrCheck()
    {
        int v = 1;
        for (int i = 0; i < 255; i++) { Exp[i] = v; Log[v] = i; v <<= 1; if (v >= 256) v ^= 0x11D; }
        for (int i = 255; i < 512; i++) Exp[i] = Exp[i - 255];
    }
    static int GMul(int a, int b) => a == 0 || b == 0 ? 0 : Exp[Log[a] + Log[b]];

    // ---------------- tiny PNG writer (grayscale, 4-module quiet zone) ----------------

    static void WritePng(string path, QrMatrix q, int scale)
    {
        int quiet = 4, n = (q.Size + 2 * quiet) * scale;
        var raw = new MemoryStream();
        for (int y = 0; y < n; y++)
        {
            raw.WriteByte(0);
            for (int x = 0; x < n; x++)
            {
                int mx = x / scale - quiet, my = y / scale - quiet;
                bool dark = mx >= 0 && my >= 0 && mx < q.Size && my < q.Size && q.Dark[my, mx];
                raw.WriteByte(dark ? (byte)0 : (byte)255);
            }
        }
        var z = new MemoryStream();
        z.WriteByte(0x78); z.WriteByte(0x01);
        using (var def = new DeflateStream(z, CompressionLevel.Optimal, true)) raw.WriteTo(def);
        uint adler = Adler32(raw.ToArray());
        z.WriteByte((byte)(adler >> 24)); z.WriteByte((byte)(adler >> 16)); z.WriteByte((byte)(adler >> 8)); z.WriteByte((byte)adler);
        using (var f = File.Create(path))
        {
            f.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            var ihdr = new byte[13];
            BE(ihdr, 0, (uint)n); BE(ihdr, 4, (uint)n); ihdr[8] = 8; ihdr[9] = 0;
            Chunk(f, "IHDR", ihdr); Chunk(f, "IDAT", z.ToArray()); Chunk(f, "IEND", new byte[0]);
        }
    }

    static void BE(byte[] b, int o, uint v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

    static void Chunk(Stream s, string type, byte[] body)
    {
        var len = new byte[4]; BE(len, 0, (uint)body.Length); s.Write(len, 0, 4);
        var tb = Encoding.ASCII.GetBytes(type); s.Write(tb, 0, 4); s.Write(body, 0, body.Length);
        var crcData = new byte[4 + body.Length]; Array.Copy(tb, crcData, 4); Array.Copy(body, 0, crcData, 4, body.Length);
        var crc = new byte[4]; BE(crc, 0, Crc32(crcData)); s.Write(crc, 0, 4);
    }

    static uint Crc32(byte[] data)
    {
        uint c = 0xFFFFFFFF;
        foreach (byte b in data) { c ^= b; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1; }
        return c ^ 0xFFFFFFFF;
    }

    static uint Adler32(byte[] data)
    {
        uint a = 1, b = 0;
        foreach (byte x in data) { a = (a + x) % 65521; b = (b + a) % 65521; }
        return b << 16 | a;
    }
}
