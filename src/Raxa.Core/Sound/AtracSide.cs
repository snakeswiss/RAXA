// SPDX-License-Identifier: GPL-2.0-or-later
using static Raxa.Core.Sound.AtracTables;

namespace Raxa.Core.Sound;

/// <summary>The numbers that go with the lines: step sizes, loudness and code tables of each unit, always in the shortest of the ways that the format knows.</summary>
static class AtracSide
{
    /// <summary>Keeps the cheapest way and writes only that one.</summary>
    sealed class Least { public int Bits = int.MaxValue; public Action<BitWriter>? Way; public void Offer(int bits, Action<BitWriter> way) { if (bits < Bits) { Bits = bits; Way = way; } } public void To(BitWriter w) => Way!(w); }
    const int No = 100000;
    static int Cost(Codes c, int s) { int l = c.Len[s]; return l == 0 ? No : l; }

    /// <summary>The end of the list is often all ones or zeros and has short forms.</summary>
    static IEnumerable<(int fill, int n, int split)> Ends(int[] v, int n, bool second)
    {
        yield return (0, n, 0); int z = n; while (z > 0 && v[z - 1] == 0) z--; if (z < n && z < 32) yield return (1, z, 0); int o = n; while (o > 0 && (v[o - 1] == 1 || second && v[o - 1] == 0)) o--; if (o < n && o < 32) yield return (2, o, 0);
        if (second) { for (int s = 3; s <= 6; s++) { int a = z - s; if (a < 0 && z < n) { a = 0; } if (a >= 0 && a < 32 && Enumerable.Range(a, Math.Min(s, n - a)).All(i => v[i] == 1) && a + s >= z) yield return (3, a, s - 3); } }
        else for (int s = 1; s <= 4 && s <= n; s++) if (z <= n - s) { int a = n - s; while (a > 0 && v[a - 1] == 1) a--; if (a < 32) yield return (3, a, s - 1); }
    }
    static void PutEnd(BitWriter w, (int fill, int n, int split) e) { w.Put(e.fill, 2); if (e.fill > 0) w.Put(e.n, 5); if (e.fill == 3) w.Put(e.split, 2); }
    static int EndBits((int fill, int n, int split) e, int[] v, int n, bool second) => 2 + (e.fill > 0 ? 5 : 0) + (e.fill == 3 ? 2 : 0) + (e.fill == 2 && second ? n - e.n : 0);
    static void PutRest(BitWriter w, (int fill, int n, int split) e, int[] v, int n, bool second) { if (e.fill == 2 && second) for (int i = e.n; i < n; i++) w.Put(v[i], 1); }

    /// <summary>Step sizes. first: those of the leading channel, null for the leading channel itself.</summary>
    public static void Words(BitWriter w, int[] v, int[]? first, int n)
    {
        var best = new Least(); bool two = first != null; best.Offer(2 + 3 * n, w => { w.Put(0, 2); for (int i = 0; i < n; i++) w.Put(v[i], 3); });
        for (int wi = 0; wi < 4; wi++)
        {
            var d = v; if (wi > 0) { d = new int[32]; bool ok = true; for (int i = 0; i < n; i++) { d[i] = v[i] - WordWeights[((two ? 3 : 0) + wi - 1) * 32 + i]; ok &= d[i] is >= 0 and <= 7; } if (!ok) continue; }
            foreach (var e in Ends(d, n, two))
            {
                int k0 = wi; int eb = EndBits(e, d, n, two); var dd = d; if (e.n == 0) { best.Offer(4 + eb, w => { w.Put(3, 2); w.Put(k0, 2); PutEnd(w, e); PutRest(w, e, dd, n, two); }); continue; }
                for (int t = 0; t < 4; t++) { int b = 4 + eb + 2 + 3; for (int i = 1; i < e.n; i++) b += Cost(Word[t], d[i] - d[i - 1] & 7); int tt = t; best.Offer(b, w => { w.Put(3, 2); w.Put(k0, 2); PutEnd(w, e); w.Put(tt, 2); w.Put(dd[0], 3); for (int i = 1; i < e.n; i++) w.Put(Word[tt], dd[i] - dd[i - 1] & 7); PutRest(w, e, dd, n, two); }); }
                if (!two) { int lo = 7, hi = 0; for (int p = e.n; p >= 0; p--) { if (p < e.n) { lo = Math.Min(lo, d[p]); hi = Math.Max(hi, d[p]); } int span = p == e.n ? 0 : hi - lo, db = span == 0 ? 0 : span == 1 ? 1 : span <= 3 ? 2 : 3, mn = p == e.n ? 0 : lo; int pp = p; if (p < 32) best.Offer(4 + eb + 10 + 3 * p + db * (e.n - p), w => { w.Put(1, 2); w.Put(k0, 2); PutEnd(w, e); w.Put(pp, 5); w.Put(db, 2); w.Put(mn, 3); for (int i = 0; i < pp; i++) w.Put(dd[i], 3); for (int i = pp; i < e.n; i++) w.Put(dd[i] - mn, db); PutRest(w, e, dd, n, two); }); } }
                if (wi > 0) continue;
                if (two) for (int t = 0; t < 4; t++)
                {
                    int b = 2 + eb + 2, b2 = b; for (int i = 0; i < e.n; i++) { b += Cost(Word[t], v[i] - first![i] & 7); b2 += Cost(Word[t], i == 0 ? v[0] - first[0] & 7 : v[i] - v[i - 1] - first[i] + first[i - 1] & 7); } int tt = t;
                    best.Offer(b, w => { w.Put(1, 2); PutEnd(w, e); w.Put(tt, 2); for (int i = 0; i < e.n; i++) w.Put(Word[tt], v[i] - first![i] & 7); PutRest(w, e, v, n, two); });
                    best.Offer(b2, w => { w.Put(2, 2); PutEnd(w, e); w.Put(tt, 2); for (int i = 0; i < e.n; i++) w.Put(Word[tt], i == 0 ? v[0] - first![0] & 7 : v[i] - v[i - 1] - first![i] + first[i - 1] & 7); PutRest(w, e, v, n, two); });
                }
                else for (int st = 0; st < 8; st++) for (int sh = 0; sh < 16; sh++) for (int t = 0; t < 2; t++)
                {
                    int At(int i) => i < 3 ? st : st - WordShapes[(st * 16 + sh) * 9 + Segment[i] - 1]; int b = 2 + eb + 2 + 3 + 4, pairs = b; for (int i = 0; i < e.n; i++) b += Cost(Word[t], v[i] - At(i) & 7);
                    for (int i = 0; i + 1 < e.n; i += 2) { int a0 = v[i] - At(i) & 7, a1 = v[i + 1] - At(i + 1) & 7; pairs += 1 + ((a0 | a1) == 0 ? 0 : Cost(Word[t], a0) + Cost(Word[t], a1)); } if ((e.n & 1) != 0) pairs += Cost(Word[t], v[e.n - 1] - At(e.n - 1) & 7); if (Math.Min(b, pairs) >= best.Bits) continue;
                    var all = Enumerable.Range(0, e.n).Select(i => v[i] - At(i) & 7).ToArray(); int s0 = st, h0 = sh, t0 = t; bool pr = pairs < b;
                    best.Offer(Math.Min(b, pairs), w => { w.Put(2, 2); PutEnd(w, e); w.Put(pr ? 1 : 0, 1); w.Put(t0, 1); w.Put(s0, 3); w.Put(h0, 4); if (!pr) foreach (var a in all) w.Put(Word[t0], a); else { for (int i = 0; i + 1 < all.Length; i += 2) { bool zero = (all[i] | all[i + 1]) == 0; w.Put(zero ? 1 : 0, 1); if (!zero) { w.Put(Word[t0], all[i]); w.Put(Word[t0], all[i + 1]); } } if ((all.Length & 1) != 0) w.Put(Word[t0], all[^1]); } PutRest(w, e, v, n, two); });
                }
            }
        }
        best.To(w);
    }

    /// <summary>Loudness of the units.</summary>
    public static void Scales(BitWriter w, int[] v, int[]? first, int n)
    {
        var best = new Least(); best.Offer(2 + 6 * n, w => { w.Put(0, 2); for (int i = 0; i < n; i++) w.Put(v[i], 6); });
        if (first != null)
        {
            bool same = true; for (int i = 0; i < n; i++) same &= v[i] == first[i]; if (same) { w.Put(3, 2); return; }
            for (int t = 0; t < 4; t++)
            {
                int b = 4, b2 = 4, tt = t; for (int i = 0; i < n; i++) { b += Cost(Scale[t], v[i] - first[i] & 63); b2 += Cost(Scale[t], i == 0 ? v[0] - first[0] & 63 : v[i] - v[i - 1] - first[i] + first[i - 1] & 63); }
                best.Offer(b, w => { w.Put(1, 2); w.Put(tt, 2); for (int i = 0; i < n; i++) w.Put(Scale[tt], v[i] - first[i] & 63); }); best.Offer(b2, w => { w.Put(2, 2); w.Put(tt, 2); for (int i = 0; i < n; i++) w.Put(Scale[tt], i == 0 ? v[0] - first[0] & 63 : v[i] - v[i - 1] - first[i] + first[i - 1] & 63); });
            }
            best.To(w); return;
        }
        for (int wi = 0; wi < 3; wi++)
        {
            var d = new int[n]; bool ok = true; for (int i = 0; i < n; i++) { d[i] = v[i] + (wi > 0 ? ScaleWeights[(wi - 1) * 32 + i] : 0); ok &= d[i] <= 63; } if (!ok) continue; int k = wi;
            for (int t = 0; t < 4; t++) { int b = 6 + 6, tt = t; for (int i = 1; i < n; i++) b += Cost(Scale[t], d[i] - d[i - 1] & 63); best.Offer(b, w => { w.Put(3, 2); w.Put(k, 2); w.Put(tt, 2); w.Put(d[0], 6); for (int i = 1; i < n; i++) w.Put(Scale[tt], d[i] - d[i - 1] & 63); }); }
            int lo = 63, hi = 0; for (int p = n; p >= 0; p--) { if (p < n) { lo = Math.Min(lo, d[p]); hi = Math.Max(hi, d[p]); } int db = 0; while (p < n && hi - lo >= 1 << db) db++; int mn = p == n ? 0 : lo, pp = p; best.Offer(4 + 14 + 6 * p + db * (n - p), w => { w.Put(1, 2); w.Put(k, 2); w.Put(pp, 5); w.Put(db, 3); w.Put(mn, 6); for (int i = 0; i < pp; i++) w.Put(d[i], 6); for (int i = pp; i < n; i++) w.Put(d[i] - mn, db); }); }
        }
        Span<int> r = stackalloc int[n], z = stackalloc int[n];
        for (int sh = 0; sh < 64; sh++)
        {
            for (int i = 0; i < n; i++) r[i] = z[i] = v[i] + (i < 3 ? 0 : ScaleShapes[sh * 9 + Segment[i] - 1]); z.Sort(); int mid = z[n / 2];
            for (int st = Math.Max(0, mid - 1); st <= Math.Min(63, mid + 1); st++)
            {
                int lo = 99, hi = -99, step = 0; for (int i = 0; i < n; i++) { int a = r[i] - st; lo = Math.Min(lo, a); hi = Math.Max(hi, a); if (i > 0) step = Math.Max(step, Math.Abs(r[i] - r[i - 1])); } bool near = lo >= -7 && hi <= 7, small = step <= 7 && r[0] - st is >= -8 and <= 7; if (!near && !small) continue;
                for (int t = 0; t < 4; t++)
                {
                    var c = Scale[4 + t]; int b = 4 + 12, b2 = 6 + 12 + 4; for (int i = 0; i < n; i++) { if (near) b += c.Len[r[i] - st & 15]; if (small && i > 0) b2 += c.Len[r[i] - r[i - 1] & 15]; } int tt = t, s0 = st, h0 = sh;
                    if (near && b < best.Bits) { var a = r.ToArray(); best.Offer(b, w => { w.Put(2, 2); w.Put(tt, 2); w.Put(s0, 6); w.Put(h0, 6); foreach (var q in a) w.Put(Scale[4 + tt], q - s0 & 15); }); }
                    if (small && b2 < best.Bits) { var a = r.ToArray(); best.Offer(b2, w => { w.Put(3, 2); w.Put(3, 2); w.Put(tt, 2); w.Put(s0, 6); w.Put(h0, 6); w.Put(a[0] - s0 + 8, 4); for (int i = 1; i < n; i++) w.Put(Scale[4 + tt], a[i] - a[i - 1] & 15); }); }
                }
            }
        }
        best.To(w);
    }

    /// <summary>Code tables of the units; a unit without lines tells in one bit whether it takes those of the leading channel.</summary>
    public static void Tables(BitWriter w, int[] v, int[] word, int[]? first, int[]? firstWord, int n)
    {
        var best = new Least(); int cut = n; while (cut > 0 && v[cut - 1] == 0) cut--;
        foreach (int k in cut < n ? new[] { n, cut } : [n]) for (int mode = 0; mode < (first != null ? 4 : 3); mode++)
        {
            int b = 2 + 1 + (k < n ? 5 : 0), pred = 0; for (int i = 0; i < k; i++) { if (word[i] > 0) { b += mode switch { 0 => 3, 1 => Table[1].Len[v[i]], 2 => i == 0 ? Table[1].Len[v[i]] : Table[2].Len[v[i] - pred & 7], _ => Table[3].Len[v[i] - first![i] & 7] }; pred = v[i]; } else if (firstWord != null && firstWord[i] > 0) b++; } int m = mode, kk = k;
            best.Offer(b, w => { w.Put(m, 2); w.Put(kk < n ? 1 : 0, 1); if (kk < n) w.Put(kk, 5); int pred = 0; for (int i = 0; i < kk; i++) { if (word[i] > 0) { if (m == 0) w.Put(v[i], 3); else if (m == 1 || m == 2 && i == 0) w.Put(Table[1], v[i]); else if (m == 2) w.Put(Table[2], v[i] - pred & 7); else w.Put(Table[3], v[i] - first![i] & 7); pred = v[i]; } else if (firstWord != null && firstWord[i] > 0) w.Put(v[i], 1); } });
        }
        best.To(w);
    }
}
