// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Scene;

namespace Raxa.Core.Formats;

/// <summary>MGS1 model (.kmd). Vertices are relative to their bone, the picture of a face is a 16 bit hash of its file name.</summary>
public static class Kmd
{
    public static bool Is(byte[] b)
    {
        if (b.Length < 0x78) return false; var r = new Bin(b); int bones = r.I32(0), n = r.I32(4); if (n is < 1 or > 2000 || bones < 0 || bones > n * 4 + 4 || 0x20 + 0x58L * n > b.Length) return false;
        for (int i = 0; i < Math.Min(n, 4); i++) { int o = 0x20 + 0x58 * i, nv = r.I32(o + 0x34), vo = r.I32(o + 0x38); if (nv is < 0 or > 256 || vo < 0 || vo + 8L * nv > b.Length) return false; }
        return true;
    }

    public static Soup Read(byte[] b)
    {
        var r = new Bin(b); int n = r.I32(4); var s = new Soup(); var W = new Vector3[n];
        for (int i = 0; i < n; i++) { int o = 0x20 + 0x58 * i, p = r.I32(o + 0x2C); W[i] = new Vector3(r.I32(o + 0x20), r.I32(o + 0x24), r.I32(o + 0x28)) + (p >= 0 && p < i ? W[p] : Vector3.Zero); }
        for (int i = 0; i < n; i++)
        {
            int o = 0x20 + 0x58 * i, nf = r.I32(o + 4), p = r.I32(o + 0x2C), vo = r.I32(o + 0x38), fo = r.I32(o + 0x3C), no = r.I32(o + 0x44), nfo = r.I32(o + 0x48), uo = r.I32(o + 0x4C), mo = r.I32(o + 0x50);
            Vector3 P(int k) { int q = vo + 8 * k; return new Vector3(r.I16(q), r.I16(q + 2), r.I16(q + 4)) + (r.I16(q + 6) == -1 || p < 0 || p >= n ? W[i] : W[p]); }
            Vector3 N(int k) { int q = no + 8 * k; if (no == 0 || q + 6 > b.Length) return Vector3.Zero; return new Vector3(r.I16(q), r.I16(q + 2), r.I16(q + 4)) / -4096f; }
            for (int f = 0; f < nf; f++)
            {
                uint tex = r.U16(mo + 2 * f);
                void T(int a, int c, int d)
                {
                    int t = s.Add(tex, Draw.Solid, i); int k = 0;
                    foreach (int x in new[] { a, c, d }) s.Corner(t, k++, P(r.U8(fo + 4 * f + x)), nfo == 0 ? Vector3.Zero : N(r.U8(nfo + 4 * f + x)), new Vector2(r.U8(uo + 8 * f + 2 * x), r.U8(uo + 8 * f + 2 * x + 1)) / 256f);
                }
                T(0, 2, 1); if (r.U8(fo + 4 * f + 2) != r.U8(fo + 4 * f + 3)) T(0, 3, 2);
            }
        }
        // without reliable normals the winding decides
        for (int t = 0; t < s.Count; t++) { var f = s.FaceNormal(t); f = f.LengthSquared() > 0 ? Vector3.Normalize(f) : Vector3.UnitY; for (int k = 0; k < 3; k++) if (Vector3.Dot(s.N[3 * t + k], f) <= 0) s.N[3 * t + k] = f; }
        return s;
    }

    /// <summary>PCX picture with 16 or 256 colours.</summary>
    public static Picture Pcx(byte[] b)
    {
        if (b.Length < 128 || b[0] != 10) throw new FormatException("not a PCX picture");
        var r = new Bin(b); int bpp = b[3], w = r.U16(8) - r.U16(4) + 1, h = r.U16(10) - r.U16(6) + 1, planes = b[65], line = r.U16(66), o = 128, total = planes * line * h; var d = new byte[total];
        if (w is < 1 or > 4096 || h is < 1 or > 4096) throw new FormatException("bad PCX size");
        for (int i = 0; i < total && o < b.Length;) { int c = b[o++], n = 1; if (b[2] == 1 && (c & 0xC0) == 0xC0) { n = c & 63; if (o >= b.Length) break; c = b[o++]; } while (n-- > 0 && i < total) d[i++] = (byte)c; }
        var px = new byte[4 * w * h]; bool big = bpp == 8 && planes == 1; int pal = big ? b.Length - 768 : 16;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int q = 4 * (y * w + x), row = y * planes * line; px[q + 3] = 255;
                if (bpp == 8 && planes == 3) { px[q] = d[row + x]; px[q + 1] = d[row + line + x]; px[q + 2] = d[row + 2 * line + x]; continue; }
                int v = 0; if (big) v = d[row + x]; else if (planes == 1) v = d[row + x * bpp / 8] >> (8 - bpp - x * bpp % 8) & ((1 << bpp) - 1); else for (int k = 0; k < planes; k++) v |= (d[row + k * line + x / 8] >> (7 - x % 8) & 1) << k;
                px[q] = b[pal + 3 * v]; px[q + 1] = b[pal + 3 * v + 1]; px[q + 2] = b[pal + 3 * v + 2]; if (px[q] == 0 && px[q + 1] == 0 && px[q + 2] == 0 && v == 0) px[q + 3] = 0;
            }
        return new Picture(w, h, px);
    }

    /// <summary>16 bit name hash of MGS1.</summary>
    public static uint NameHash(string s) { uint h = 0; foreach (char c in s) h = ((h << 5 | h >> 11) + c) & 0xFFFF; return h; }
}
