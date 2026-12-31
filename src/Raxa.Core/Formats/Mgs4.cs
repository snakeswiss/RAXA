// SPDX-License-Identifier: GPL-2.0-or-later
using System.IO.Compression;
using System.Numerics;
using Raxa.Core.Scene;

namespace Raxa.Core.Formats;

/// <summary>Files of MGS4 and MGO2: models (.mdn), picture lists (.txn), picture data (.dld, .dlz). PS3 = big-endian, PC = little-endian.</summary>
public static class Mgs4
{
    public static bool IsMdn(byte[] b) => b.Length > 0x80 && (b[0] == 'M' && b[1] == 'D' && b[2] == 'N' && b[3] == ' ' || b[3] == 'M' && b[2] == 'D' && b[1] == 'N' && b[0] == ' ');

    public static Soup Mdn(byte[] b)
    {
        bool big = b[0] == 'M'; var r = new Bin(b, big); int h = 0;
        // the counts follow the magic word and the name
        foreach (int t in new[] { 8, 4, 16, 12 }) if (Plausible(r, t)) { h = t; break; }
        if (h == 0) throw new FormatException("unknown MDN header");
        int C(int i) => r.I32(h + 4 * i); int O(int i) => r.I32(h + 0x20 + 4 * i);
        int nm = C(2), nt = C(6), mo = O(2), fo = O(3), dfs = O(4), ma = O(5), to = O(6), vb = r.I32(h + 0x40), fb = r.I32(h + 0x48); var s = new Soup(); int order = 0;
        for (int i = 0; i < nm; i++)
        {
            int m = mo + 0x50 * i, nf = r.I32(m + 8), f0 = r.I32(m + 12), vid = r.I32(m + 16), nv = r.I32(m + 24), d = dfs + 0x30 * vid; var pos = r.Vec(m + 0x40).F;
            int cnt = r.I32(d + 4), st = r.I32(d + 8), at = vb + r.I32(d + 12); int op = -1, on = -1, ou = -1, oc = -1, fp = 0, fn = 0, fu = 0, fc = 0;
            for (int k = 0; k < Math.Min(cnt, 16); k++)
            {
                int e = r.U8(d + 16 + k), q = r.U8(d + 32 + k);
                switch (e & 15) { case 0: op = q; fp = e >> 4; break; case 2: on = q; fn = e >> 4; break; case 3: oc = q; fc = e >> 4; break; case 8: ou = q; fu = e >> 4; break; }
            }
            if (op < 0 || st <= 0) continue;
            float Comp(int q, int fmt, int k) => fmt == 7 ? r.F16(q + 2 * k) : fmt is 8 or 9 ? r.U8(q + k) / 255f : r.F32(q + 4 * k);
            Vector3 N(int q)
            {
                if (fn != 10) return new(Comp(q, fn, 0), Comp(q, fn, 1), Comp(q, fn, 2));
                int v = r.I32(q); return new((v << 21 >> 21) / 1023f, (v << 10 >> 21) / 1023f, (v >> 22) / 511f);
            }
            for (int k = 0; k < nf; k++, order++)
            {
                int f = fo + 0x10 * (f0 + k), type = r.I16(f), n = r.U16(f + 2), io = fb + r.I32(f + 4), mat = ma + 0x70 * r.I32(f + 8); int di = r.I32(mat + 16); uint tex = di >= 0 && di < nt ? r.U32(to + 0x20 * di) & 0xFFFFFF : 0;
                var mode = r.I32(mat) is var fl && (fl & 0) != 0 ? Draw.Cutout : Draw.Solid;
                void T(int a, int c, int e)
                {
                    if (a == c || c == e || a == e || a >= nv || c >= nv || e >= nv) return; int t = s.Add(tex, mode, order), z = 0;
                    foreach (int v in new[] { a, c, e }) { int q = at + st * v; s.Corner(t, z++, new Vector3(Comp(q + op, fp, 0), Comp(q + op, fp, 1), Comp(q + op, fp, 2)) + pos, on >= 0 ? N(q + on) : Vector3.Zero, ou >= 0 ? new(Comp(q + ou, fu, 0), Comp(q + ou, fu, 1)) : default, 255, null); }
                }
                if (type == 4) { for (int z = 2; z < n; z++) if ((z & 1) == 0) T(r.U16(io + 2 * z - 4), r.U16(io + 2 * z - 2), r.U16(io + 2 * z)); else T(r.U16(io + 2 * z - 2), r.U16(io + 2 * z - 4), r.U16(io + 2 * z)); }
                else for (int z = 0; z + 2 < n; z += 3) T(r.U16(io + 2 * z), r.U16(io + 2 * z + 2), r.U16(io + 2 * z + 4));
            }
        }
        s.Orient(); return s;
    }

    static bool Plausible(Bin r, int h)
    {
        if (h + 0x54 > r.Length) return false;
        for (int i = 0; i < 8; i++) { int c = r.I32(h + 4 * i), o = r.I32(h + 0x20 + 4 * i); if (c is < 0 or > 100000 || o < 0 || o > r.Length || c > 0 && o < 0x40) return false; }
        return r.I32(h + 8) > 0 && r.I32(h + 0x40) > 0 && r.I32(h + 0x40) < r.Length && r.I32(h + 0x48) < r.Length;
    }

    /// <summary>Data that games keep in "segs" blocks: deflated pieces with a small table.</summary>
    public static byte[] Unpack(byte[] b)
    {
        bool big = b[0] == 's'; var r = new Bin(b, big); var o = new MemoryStream(); int at = 0;
        while (at + 16 <= b.Length)
        {
            if (!(b[at] == 's' && b[at + 1] == 'e' && b[at + 2] == 'g' && b[at + 3] == 's') && !(b[at + 3] == 's' && b[at + 2] == 'e' && b[at + 1] == 'g' && b[at] == 's')) { at += 16; continue; }
            int n = r.U16(at + 6), end = at + 16 + 8 * n;
            for (int i = 0; i < n; i++)
            {
                int e = at + 16 + 8 * i, z = r.U16(e), full = r.U16(e + 2), q = r.I32(e + 4); bool packed = (q & 1) != 0; q = at + (q & ~1); if (z == 0) z = 0x10000; if (full == 0) full = 0x10000;
                if (packed || z != full) { using var d = new DeflateStream(new MemoryStream(b, q, Math.Min(z, b.Length - q)), CompressionMode.Decompress); d.CopyTo(o); } else o.Write(b, q, z);
                end = Math.Max(end, q + z);
            }
            at = (end + 15) & ~15;
        }
        return o.ToArray();
    }

    public static bool IsSegs(byte[] b) => b.Length > 16 && (b[0] == 's' && b[1] == 'e' && b[2] == 'g' && b[3] == 's' || b[3] == 's' && b[2] == 'e' && b[1] == 'g' && b[0] == 's');

    public sealed record Blob(uint Id, int Entry, int Priority, byte[] Data);

    /// <summary>Picture data blocks of an unpacked .dld.</summary>
    public static List<Blob> Dld(byte[] b, bool big)
    {
        var r = new Bin(b, big); var l = new List<Blob>(); int o = 0;
        while (o + 0x20 <= b.Length)
        {
            int size = r.I32(o + 16); if (b[o] == 0 && size == 0 && r.U32(o + 8) == 0) { o += 16; continue; }
            if (size < 0 || o + 0x20L + size > b.Length) break;
            if (size > 0) l.Add(new(r.U32(o + 8), r.I32(o + 24), b[o + 1], r.Bytes(o + 0x20, size))); o = (o + 0x20 + size + 15) & ~15;
        }
        return l;
    }

    /// <summary>Pictures of a .txn; data comes from the .dld blocks when the file itself only holds the list.</summary>
    public static Dictionary<uint, Picture> Txn(byte[] b, bool big, ILookup<(uint, int), Blob> blobs)
    {
        var r = new Bin(b, big); var o = new Dictionary<uint, Picture>(); int n = r.I32(8), io = r.I32(12), m = r.I32(16), to = r.I32(20);
        if (r.U32(0) != 0 || n is < 0 or > 20000 || io < 0x20 || to < 0x20 || io + 16L * n > b.Length || to + 48L * m > b.Length) throw new FormatException("not a TXN list");
        for (int i = 0; i < m; i++)
        {
            int e = to + 48 * i, img = r.I32(e + 20), idx = (img - io) / 16; if (idx < 0 || idx >= n) continue; uint tex = r.U32(e + 4) & 0xFFFFFF, tri = r.U32(e + 8);
            int w = r.U16(img), h = r.U16(img + 2), cc = r.U16(img + 4) & 0xFF; int need = Size(cc, w, h); if (need <= 0) continue;
            byte[]? d = null; foreach (var x in blobs[(tri, idx)]) if (x.Data.Length >= need && (d == null || x.Data.Length > d.Length)) d = x.Data;
            if (d == null) { int q = r.I32(img + 8); if (q > 0 && q + need <= b.Length && !blobs.Contains((tri, idx))) d = b[q..(q + need)]; }
            if (d == null)
            {
                // only the smaller copies are here
                foreach (var x in blobs[(tri, idx)]) { int W = w, H = h; while (W > 4 && H > 4) { W /= 2; H /= 2; if (Size(cc, W, H) <= x.Data.Length) { o.TryAdd(tex, Decode(cc, W, H, x.Data)); break; } } if (o.ContainsKey(tex)) break; }
                continue;
            }
            o.TryAdd(tex, Decode(cc, w, h, d));
        }
        return o;
    }

    static int Size(int cc, int w, int h) => cc switch { 9 => (w + 3) / 4 * ((h + 3) / 4) * 8, 10 or 11 => (w + 3) / 4 * ((h + 3) / 4) * 16, 3 or 0 => 4 * w * h, _ => 0 };

    static Picture Decode(int cc, int w, int h, byte[] d)
    {
        if (cc is 9 or 10 or 11) return Dxt.Decode(d, 0, w, h, cc == 9 ? 1 : cc == 10 ? 3 : 5);
        var px = new byte[4 * w * h]; for (int i = 0; i < w * h; i++) { px[4 * i] = d[4 * i + 1]; px[4 * i + 1] = d[4 * i + 2]; px[4 * i + 2] = d[4 * i + 3]; px[4 * i + 3] = d[4 * i]; } return new(w, h, px);
    }
}

/// <summary>Block compressed pictures and .dds files.</summary>
public static class Dxt
{
    public static bool IsDds(byte[] b) => b.Length > 128 && b[0] == 'D' && b[1] == 'D' && b[2] == 'S' && b[3] == ' ';

    public static Picture Dds(byte[] b)
    {
        var r = new Bin(b); int h = r.I32(12), w = r.I32(16); uint cc = r.U32(84); if (cc is 0x31545844 or 0x33545844 or 0x35545844) return Decode(b, 128, w, h, (int)(cc >> 24) - '0');
        int bpp = r.I32(88) / 8; if (cc != 0 || bpp is not (3 or 4)) throw new FormatException("this DDS kind is not supported"); uint[] m = [r.U32(92), r.U32(96), r.U32(100), r.U32(104)]; var px = new byte[4 * w * h];
        for (int i = 0; i < w * h; i++) { int q = 128 + bpp * i; uint v = (uint)(b[q] | b[q + 1] << 8 | b[q + 2] << 16) | (bpp == 4 ? (uint)b[q + 3] << 24 : 0); for (int k = 0; k < 4; k++) px[4 * i + k] = m[k] == 0 ? (byte)255 : (byte)((v & m[k]) >> BitOperations.TrailingZeroCount(m[k])); }
        return new(w, h, px);
    }

    public static Picture Decode(byte[] d, int o, int w, int h, int kind)
    {
        var px = new byte[4 * w * h]; Span<byte> c = stackalloc byte[16]; Span<byte> al = stackalloc byte[16]; Span<int> a = stackalloc int[8];
        for (int by = 0; by < h; by += 4)
            for (int bx = 0; bx < w; bx += 4)
            {
                al.Fill(255);
                if (kind == 3) { for (int i = 0; i < 16; i++) al[i] = (byte)((d[o + i / 2] >> (4 * (i & 1)) & 15) * 17); o += 8; }
                else if (kind == 5)
                {
                    a[0] = d[o]; a[1] = d[o + 1]; if (a[0] > a[1]) for (int i = 1; i < 7; i++) a[i + 1] = ((7 - i) * a[0] + i * a[1]) / 7; else { for (int i = 1; i < 5; i++) a[i + 1] = ((5 - i) * a[0] + i * a[1]) / 5; a[6] = 0; a[7] = 255; }
                    ulong v = 0; for (int i = 0; i < 6; i++) v |= (ulong)d[o + 2 + i] << (8 * i); for (int i = 0; i < 16; i++) al[i] = (byte)a[(int)(v >> (3 * i) & 7)]; o += 8;
                }
                int c0 = d[o] | d[o + 1] << 8, c1 = d[o + 2] | d[o + 3] << 8; uint ix = BitConverter.ToUInt32(d, o + 4); o += 8;
                void Put(Span<byte> t, int k, int v) { t[4 * k] = (byte)((v >> 11 & 31) * 255 / 31); t[4 * k + 1] = (byte)((v >> 5 & 63) * 255 / 63); t[4 * k + 2] = (byte)((v & 31) * 255 / 31); t[4 * k + 3] = 255; }
                Put(c, 0, c0); Put(c, 1, c1);
                for (int k = 0; k < 3; k++) if (kind != 1 || c0 > c1) { c[8 + k] = (byte)((2 * c[k] + c[4 + k]) / 3); c[12 + k] = (byte)((c[k] + 2 * c[4 + k]) / 3); } else { c[8 + k] = (byte)((c[k] + c[4 + k]) / 2); c[12 + k] = 0; }
                c[11] = 255; c[15] = (byte)(kind != 1 || c0 > c1 ? 255 : 0);
                for (int i = 0; i < 16; i++) { int x = bx + i % 4, y = by + i / 4; if (x >= w || y >= h) continue; int q = 4 * (y * w + x), k = 4 * (int)(ix >> (2 * i) & 3); px[q] = c[k]; px[q + 1] = c[k + 1]; px[q + 2] = c[k + 2]; px[q + 3] = kind == 1 ? c[k + 3] : al[i]; }
            }
        return new(w, h, px);
    }
}
