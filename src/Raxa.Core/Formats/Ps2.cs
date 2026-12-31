// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Scene;

namespace Raxa.Core.Formats;

/// <summary>PS2 models: .mdl / .mdc / .mdb of MGS3 and MGO1, .kms of MGS2, .rcm (grass). The picture of a strip is a name hash.</summary>
public static class Ps2Model
{
    public static bool IsMdl(byte[] b) => b.Length > 0x40 && b[0] == 'M' && b[1] == 'D' && (b[2] is (byte)'B' or (byte)'L' or (byte)'C') && b[3] is (byte)' ' or (byte)'l';
    public static bool IsKms(byte[] b) => b.Length > 0x80 && (BitConverter.ToUInt32(b) & 0xFFFFFF) is 0xC81371 or 0xB253A3 or 0xCB7D83;
    public static bool IsRcm(byte[] b) => b.Length > 0x10 && b[0] == 'C' && b[1] == 'L' && b[2] == 'O' && b[3] == 'N';

    /// <summary>Strip corners -> triangles. skip[i]: no triangle ends at corner i.</summary>
    static void Strip(Soup s, uint tex, Draw mode, int order, Vector3[] P, Vector3[] N, Vector2[] U, Func<int, bool> skip, Func<int, float>? A = null, Func<int, Vector3>? C = null)
    {
        for (int i = 2; i < P.Length; i++)
        {
            if (skip(i)) continue; int a = i - 2, b = i - 1, c = i; var f = Vector3.Cross(P[b] - P[a], P[c] - P[a]); if (f.LengthSquared() < 1e-9f) continue;
            if (Vector3.Dot(f, N[a] + N[b] + N[c]) < 0) (a, b) = (b, a); int t = s.Add(tex, mode, order);
            foreach (var (k, v) in new[] { (0, a), (1, b), (2, c) }) s.Corner(t, k, P[v], N[v], U[v], A?.Invoke(v) ?? 255, C?.Invoke(v));
        }
    }

    public static Soup Mdl(byte[] b)
    {
        var r = new Bin(b); bool mdb = b[2] == 'B', full = mdb || b[2] == 'C' && b[3] == 'l'; int nm = r.I32(12), mo = r.I32(24); float sc = full ? 1 : 1 / 16f; var s = new Soup(); int order = 0;
        for (int i = 0; i < nm; i++)
        {
            int o = mo + 0x40 * i; uint f = r.U32(o + 4); int n = r.I32(o + 8), vo = r.I32(o + 12); var org = mdb ? r.Vec(o + 0x30).F : Vector3.Zero; var mode = (f & 0x180) != 0 && f != 0x80 ? Draw.Decal : Draw.Solid;
            for (int k = 0; k < n; k++, order++)
            {
                int q = vo + 0x20 * k, nv = r.I32(q + 4), st = r.I32(q + 8), dat = r.I32(q + 24), co = r.I32(q + 28); uint tex = r.U32(q + 12); var P = new Vector3[nv]; var N = new Vector3[nv]; var U = new Vector2[nv];
                for (int v = 0; v < nv; v++)
                {
                    int a = dat + 8 * st * v; P[v] = new Vector3(r.I16(a), r.I16(a + 2), r.I16(a + 4)) * sc + org; N[v] = new Vector3(r.I16(a + 8), r.I16(a + 10), r.I16(a + 12)) / (mdb ? -4096f : 4096f);
                    if (st >= 3) U[v] = new Vector2(r.I16(a + 16), r.I16(a + 18)) / 4096f;
                }
                Strip(s, tex, mode, order, P, N, U, v => (r.U16(dat + 8 * st * v + 6) & 0x8000) != 0,
                    co != 0 ? v => Math.Min(255, r.U8(co + 4 * v + 3) * 2) : null, co != 0 ? v => new Vector3(r.U8(co + 4 * v), r.U8(co + 4 * v + 1), r.U8(co + 4 * v + 2)) / 128f : null);
            }
        }
        return s;
    }

    /// <summary>Where the game puts the model: things and people stand at zero until a script moves them.</summary>
    public static Vector3 Place(byte[] b) { var r = new Bin(b); return new Vector3(r.F32(0x34), r.F32(0x38), r.F32(0x3C)); }
    /// <summary>A model with a place of its own or bigger than a thing is part of the map; people have a head word of their own.</summary>
    public static bool KmsMap(byte[] b) { var r = new Bin(b); return (r.U32(0) & 0xFFFFFF) == 0xC81371 && (Place(b).Length() > 1 || Enumerable.Range(0, 3).Any(k => r.F32(0x28 + 4 * k) - r.F32(0x1C + 4 * k) > 5000 || Math.Abs(r.F32(0x28 + 4 * k) + r.F32(0x1C + 4 * k)) > 6000)); }

    public static Soup Kms(byte[] b)
    {
        var r = new Bin(b); int n = Math.Max(r.I32(4), Math.Min(r.I32(8), 4096)), order = 0; var s = new Soup(); if (n is < 1 or > 4096) throw new FormatException("bad KMS node count");
        while (0x40 + 0x40 * n > b.Length) n--;
        var W = new Vector3[n]; for (int i = 0; i < n; i++) { int o = 0x40 + 0x40 * i, p = r.I32(o + 0x2C); W[i] = r.Vec(o + 0x20).F + (p >= 0 && p < i ? W[p] : Place(b)); }
        for (int i = 0; i < n; i++)
        {
            int o = 0x40 + 0x40 * i, np = r.I32(o + 4), po = r.I32(o + 0x30);
            for (int k = 0; k < np && po > 0; k++, order++)
            {
                int q = po + 0x30 * k, nv = r.U16(q + 4), vo = r.I32(q + 20), no = r.I32(q + 24), uo = r.I32(q + 28); uint tex = r.U32(q + 8) & 0xFFFFFF; if (nv < 3 || vo == 0) continue;
                var P = new Vector3[nv]; var N = new Vector3[nv]; var U = new Vector2[nv];
                for (int v = 0; v < nv; v++)
                {
                    P[v] = new Vector3(r.I16(vo + 8 * v), r.I16(vo + 8 * v + 2), r.I16(vo + 8 * v + 4)) + W[i]; if (no != 0) N[v] = new Vector3(r.I16(no + 8 * v), r.I16(no + 8 * v + 2), r.I16(no + 8 * v + 4)) / 4096f;
                    if (uo != 0) U[v] = new Vector2(r.I16(uo + 4 * v), r.I16(uo + 4 * v + 2)) / 4096f;
                }
                Strip(s, tex, Draw.Solid, order, P, N, U, v => no != 0 && (r.U16(no + 8 * v + 6) & 0x8000) != 0);
            }
        }
        return s;
    }

    public static Soup Rcm(byte[] b)
    {
        var r = new Bin(b); uint tex = r.U32(8); int n = r.I32(12); var P = new Vector3[n]; var N = new Vector3[n]; var U = new Vector2[n]; var s = new Soup();
        for (int i = 0; i < n; i++) { int o = 16 + 24 * i; P[i] = new Vector3(r.I16(o), r.I16(o + 2), r.I16(o + 4)) / 16f; N[i] = new Vector3(r.I16(o + 8), r.I16(o + 10), r.I16(o + 12)) / 4096f; U[i] = new Vector2(r.I16(o + 16), r.I16(o + 18)) / 4096f; }
        Strip(s, tex, Draw.Solid, 0, P, N, U, i => (r.U16(16 + 24 * i + 6) & 0x8000) != 0); return s;
    }
}

/// <summary>PS2 texture page file (.tri): pictures lie in graphics memory layout, each entry names one with its registers.</summary>
public static class Tri
{
    static readonly int[] B32 = [0, 1, 4, 5, 16, 17, 20, 21, 2, 3, 6, 7, 18, 19, 22, 23, 8, 9, 12, 13, 24, 25, 28, 29, 10, 11, 14, 15, 26, 27, 30, 31];
    static readonly int[] B4 = [0, 2, 8, 10, 1, 3, 9, 11, 4, 6, 12, 14, 5, 7, 13, 15, 16, 18, 24, 26, 17, 19, 25, 27, 20, 22, 28, 30, 21, 23, 29, 31];
    static readonly int[] C32 = [0, 1, 4, 5, 8, 9, 12, 13, 2, 3, 6, 7, 10, 11, 14, 15];
    static readonly int[] C8 = Make8(), C4 = Make4();

    static int[] Make8()
    {
        int[] e = [0, 4, 16, 20, 32, 36, 48, 52, 2, 6, 18, 22, 34, 38, 50, 54, 8, 12, 24, 28, 40, 44, 56, 60, 10, 14, 26, 30, 42, 46, 58, 62, 33, 37, 49, 53, 1, 5, 17, 21, 35, 39, 51, 55, 3, 7, 19, 23, 41, 45, 57, 61, 9, 13, 25, 29, 43, 47, 59, 63, 11, 15, 27, 31];
        int[] o = [32, 36, 48, 52, 0, 4, 16, 20, 34, 38, 50, 54, 2, 6, 18, 22, 40, 44, 56, 60, 8, 12, 24, 28, 42, 46, 58, 62, 10, 14, 26, 30, 1, 5, 17, 21, 33, 37, 49, 53, 3, 7, 19, 23, 35, 39, 51, 55, 9, 13, 25, 29, 41, 45, 57, 61, 11, 15, 27, 31, 43, 47, 59, 63];
        var t = new int[256]; for (int c = 0; c < 4; c++) for (int i = 0; i < 64; i++) t[64 * c + i] = (c % 2 == 0 ? e : o)[i] + 64 * c; return t;
    }

    static int[] Make4()
    {
        int[] f = [0, 8, 32, 40, 64, 72, 96, 104], g = [16, 24, 48, 56, 80, 88, 112, 120], h = [65, 73, 97, 105, 1, 9, 33, 41], k = [81, 89, 113, 121, 17, 25, 49, 57]; var e = new int[128];
        foreach (var (row, b) in new[] { (0, f), (1, g), (2, h), (3, k) }) for (int i = 0; i < 32; i++) e[32 * row + i] = b[i % 8] + 2 * (i / 8);
        var t = new int[512]; for (int c = 0; c < 4; c++) for (int i = 0; i < 128; i++) t[128 * c + i] = (c % 2 == 0 ? e[i] : e[i / 32 * 32 + (i % 32 / 8 * 8 + (i % 8 + 4) % 8)]) + 128 * c; return t;
    }

    static int A32(int x, int y, int bp, int bw) => (bp * 64 + (y / 32 * bw + x / 64) * 2048 + B32[y % 32 / 8 * 8 + x % 64 / 8] * 64 + y % 8 / 2 * 16 + C32[y % 2 * 8 + x % 8]) * 4;
    static int A8(int x, int y, int bp, int bw) => bp * 256 + (y / 64 * (bw / 2) + x / 128) * 8192 + B32[y % 64 / 16 * 8 + x % 128 / 16] * 256 + C8[y % 16 * 16 + x % 16];
    static int A4(int x, int y, int bp, int bw) => bp * 512 + (y / 128 * (bw / 2) + x / 128) * 16384 + B4[y % 128 / 16 * 4 + x % 128 / 32] * 512 + C4[y % 16 * 32 + x % 32];

    public static Dictionary<uint, Picture> Read(byte[] b)
    {
        var r = new Bin(b); int rows = r.I32(4), crows = r.I32(12), n = r.I32(16), io = r.I32(24), co = r.I32(28); if (n is < 1 or > 20000 || 0x20 + 0xA0L * n > b.Length || rows is < 0 or > 1 << 20) throw new FormatException("not a TRI texture file");
        byte[] Upload(int h, int from, int extra) { var g = new byte[h * 256 + extra]; for (int y = 0; y < h; y++) for (int x = 0; x < 64; x++) { int a = A32(x, y, 0, 1); if (a + 4 <= g.Length) Buffer.BlockCopy(b, from + 256 * y + 4 * x, g, a, 4); } return g; }
        var gs = Upload(rows, io, 0); var cl = Upload(crows, co, 1024); var o = new Dictionary<uint, Picture>();
        for (int i = 0; i < n; i++)
        {
            int e = 0x20 + 0xA0 * i; float uo = r.F32(e), vo = r.F32(e + 4), us = r.F32(e + 8), vs = r.F32(e + 12); uint code = r.U32(e + 16); ulong t0 = 0, t2 = 0;
            for (int k = 3; k < 8; k++) { ulong v = r.U64(e + 16 * k); int reg = r.U8(e + 16 * k + 8); if (reg == 6) t0 = v; else if (reg == 0x16) t2 = v; }
            int Bits(ulong v, int lo, int c) => (int)(v >> lo & ((1UL << c) - 1)); int bp = Bits(t0, 0, 14), bw = Bits(t0, 14, 6), psm = Bits(t0, 20, 6), W = 1 << Bits(t0, 26, 4), H = 1 << Bits(t0, 30, 4), cbp = Bits(t2, 37, 14), csa = Bits(t0, 56, 5); if (psm is not (0x13 or 0x14)) continue;
            int x0 = (int)MathF.Round(uo * W), y0 = (int)MathF.Round(vo * H), w = (int)MathF.Round((uo + us) * W) - x0, h = (int)MathF.Round((vo + vs) * H) - y0; if ((w & 7) == 7) w++; if ((h & 7) == 7) h++; if (w is < 1 or > 1024 || h is < 1 or > 1024) continue; var px = new byte[4 * w * h]; bool holes = false;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int X = (x0 + x) & (W - 1), Y = (y0 + y) & (H - 1), v; if (psm == 0x13) v = gs[Math.Min(A8(X, Y, bp, bw), gs.Length - 1)]; else { int a = A4(X, Y, bp, bw), q = gs[Math.Min(a >> 1, gs.Length - 1)]; v = ((a & 1) != 0 ? q >> 4 : q & 15) + 16 * (csa & 15); }
                    int c = (v & ~0x18) | ((v & 8) << 1) | ((v & 16) >> 1), p = Math.Min(A32(c % 16, c / 16, cbp, 1), cl.Length - 4), d = 4 * (y * w + x); px[d] = cl[p]; px[d + 1] = cl[p + 1]; px[d + 2] = cl[p + 2]; px[d + 3] = (byte)Math.Min(cl[p + 3] * 255 / 128, 255); holes |= px[d + 3] < 200;
                }
            o[code] = new Picture(w, h, px);
        }
        return o;
    }
}
