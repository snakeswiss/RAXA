// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Scene;

namespace Raxa.Core.Formats;

/// <summary>
/// Writes a level model (.mdp + .mdpb): faces are grouped in square cells, turned into strips a picture, one vertex buffer a mesh
/// with u16 numbers (the form of the stock lorry, fork lift and sea). Every mesh costs about 370 bytes of memory on the PSP and every
/// strip 170, so small groups join their neighbours.
/// </summary>
public static class MdpWriter
{
    const uint Group = 0x7A07AA;

    public sealed class Options
    {
        public double Cell = 5000, Reach = 6000; public int Few = 12;
        public double Far = 40000, FarCell = 20000, FarReach = 26000; public int FarFew = 60;
        public double DecalCell = 8000, DecalReach = 10000; public int DecalFew = 60;
        /// <summary>For a model that stands around the camera: faces of one order make a piece, without vertex colours. The game leaves out every see-through piece whose middle is behind the camera.</summary>
        public bool Around;
    }

    readonly record struct Vtx(int X, int Y, int Z, short Nx, short Ny, short Nz, int U, int V, byte R, byte G, byte B, byte A);
    sealed class Strip { public uint Tex; public List<Vtx> V = []; public int Order; }
    sealed class MeshOut { public uint Flag; public List<Strip> Strips = []; }

    public sealed record Result(byte[] Mdp, byte[] Mdpb, int Meshes, int Strips, int Corners, int Steps)
    {
        /// <summary>Memory the display lists take besides the files.</summary>
        public int Runtime => 370 * Meshes + 170 * Strips;
    }

    sealed class TooLong : Exception;
    /// <summary>A piece of the model can be 65 m long at most.</summary>
    public static Result Write(Soup s, uint nameHash, Options? opt = null) { try { return Make(s, nameHash, opt); } catch (TooLong) { return Make(s.CutLong(30000), nameHash, opt); } }

    static Result Make(Soup s, uint nameHash, Options? opt)
    {
        opt ??= new();
        s = CutLongTiles(s);
        var groups = new Dictionary<(uint, int, int, int), List<int>>();
        var picks = new List<(uint flag, bool far, List<int> tris)>();
        var by = new Dictionary<(uint, bool), List<int>>();
        for (int t = 0; t < s.Count; t++)
        {
            uint f = 4 | (uint)s.Mode[t];
            if (((uint)s.Mode[t] & 0x100) != 0) f |= 0x200;
            float m = 0; for (int k = 0; k < 3; k++) { var p = s.P[3 * t + k]; m = Math.Max(m, Math.Max(Math.Abs(p.X), Math.Abs(p.Z))); }
            var key = (f, m > opt.Far);
            if (!by.TryGetValue(key, out var l)) by[key] = l = [];
            l.Add(t);
        }
        var meshes = new List<MeshOut>();
        // solid faces first, then pictures with holes, decals, light effects last
        foreach (var ((flag, far), tris) in by.OrderBy(k => (k.Key.Item1 & 0x10) != 0 ? 3 : (k.Key.Item1 & 0x100) != 0 ? 2 : (k.Key.Item1 & 0x200) != 0 ? 1 : 0).ThenBy(k => k.Key.Item1).ThenBy(k => k.Key.Item2))
        {
            bool decal = (flag & 0x100) != 0;
            var (cell, reach, few) = decal ? (opt.DecalCell, opt.DecalReach, opt.DecalFew) : far ? (opt.FarCell, opt.FarReach, opt.FarFew) : (opt.Cell, opt.Reach, opt.Few);
            foreach (var g in opt.Around ? tris.GroupBy(t => s.Order[t]).Select(q => q.ToList()) : Cells(s, tris, cell, reach, few)) meshes.Add(MakeMesh(s, opt.Around ? flag & ~4u : flag, g, decal));
        }
        return Encode(meshes.Where(m => m.Strips.Count > 0).ToList(), nameHash);
    }

    /// <summary>The PSP reads uv from 0 to 16: a face that repeats a picture more often is halved.</summary>
    static Soup CutLongTiles(Soup s)
    {
        bool Long(Soup q, int t)
        {
            var a = Vector2.Min(q.UV[3 * t], Vector2.Min(q.UV[3 * t + 1], q.UV[3 * t + 2])); var b = Vector2.Max(q.UV[3 * t], Vector2.Max(q.UV[3 * t + 1], q.UV[3 * t + 2]));
            return b.X - a.X > 14 || b.Y - a.Y > 14;
        }
        for (int round = 0; round < 24; round++)
        {
            bool any = false; for (int t = 0; t < s.Count && !any; t++) any = Long(s, t);
            if (!any) return s;
            var r = new Soup();
            for (int t = 0; t < s.Count; t++)
            {
                if (!Long(s, t)) { r.AddFrom(s, t); continue; }
                int best = 0; float len = -1;
                for (int k = 0; k < 3; k++) { float l = Vector2.Distance(s.UV[3 * t + k], s.UV[3 * t + (k + 1) % 3]); if (l > len) { len = l; best = k; } }
                int a = 3 * t + best, b = 3 * t + (best + 1) % 3, c = 3 * t + (best + 2) % 3;
                void Half(int from, bool first)
                {
                    int x = r.Add(s.Tex[t], s.Mode[t], s.Order[t]);
                    var mp = (s.P[a] + s.P[b]) / 2; var mn = (s.N[a] + s.N[b]) / 2; var mu = (s.UV[a] + s.UV[b]) / 2; var ma = (s.A[a] + s.A[b]) / 2;
                    Vector3? mc = s.C == null ? null : (s.C[a] + s.C[b]) / 2;
                    if (first) { r.Corner(x, 0, s.P[a], s.N[a], s.UV[a], s.A[a], s.C?[a]); r.Corner(x, 1, mp, mn, mu, ma, mc); }
                    else { r.Corner(x, 0, mp, mn, mu, ma, mc); r.Corner(x, 1, s.P[b], s.N[b], s.UV[b], s.A[b], s.C?[b]); }
                    r.Corner(x, 2, s.P[c], s.N[c], s.UV[c], s.A[c], s.C?[c]);
                }
                Half(a, true); Half(b, false);
            }
            s = r;
        }
        return s;
    }

    static IEnumerable<List<int>> Cells(Soup s, List<int> tris, double cell, double reach, int few)
    {
        // small (cell, picture) groups join the nearest group with the same picture
        var perTex = new Dictionary<uint, Dictionary<(int, int), List<int>>>();
        foreach (var t in tris)
        {
            var c = (s.P[3 * t] + s.P[3 * t + 1] + s.P[3 * t + 2]) / 3;
            var k = ((int)Math.Floor(c.X / cell), (int)Math.Floor(c.Z / cell));
            if (!perTex.TryGetValue(s.Tex[t], out var d)) perTex[s.Tex[t]] = d = [];
            if (!d.TryGetValue(k, out var l)) d[k] = l = [];
            l.Add(t);
        }
        var cells = new SortedDictionary<(int, int), List<int>>();
        foreach (var (_, d) in perTex)
        {
            var G = d.Select(kv =>
            {
                var lo = new Vector2(float.MaxValue); var hi = new Vector2(float.MinValue);
                foreach (var t in kv.Value) for (int k = 0; k < 3; k++) { var p = s.P[3 * t + k]; var q = new Vector2(p.X, p.Z); lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
                return (k: kv.Key, i: kv.Value, lo, hi);
            }).ToList();
            bool moved = true;
            while (moved && G.Count > 1)
            {
                moved = false;
                G.Sort((x, y) => x.i.Count.CompareTo(y.i.Count));
                for (int a = 0; a < G.Count && G[a].i.Count < few; a++)
                {
                    int best = -1; double be = 0;
                    for (int b = 0; b < G.Count; b++)
                    {
                        if (b == a) continue;
                        var e = Vector2.Max(G[a].hi, G[b].hi) - Vector2.Min(G[a].lo, G[b].lo); double x = Math.Max(e.X, e.Y);
                        var own = G[b].hi - G[b].lo;
                        if (x <= Math.Max(reach, Math.Max(own.X, own.Y)) && (best < 0 || x < be)) { best = b; be = x; }
                    }
                    if (best < 0) continue;
                    var (A, B) = (G[a], G[best]);
                    var key = A.i.Count > B.i.Count ? A.k : B.k;
                    B.i.AddRange(A.i);
                    G[best] = (key, B.i, Vector2.Min(A.lo, B.lo), Vector2.Max(A.hi, B.hi));
                    G.RemoveAt(a); moved = true; break;
                }
            }
            foreach (var g in G) { if (!cells.TryGetValue(g.k, out var l)) cells[g.k] = l = []; l.AddRange(g.i); }
        }
        return cells.Values;
    }

    static MeshOut MakeMesh(Soup s, uint flag, List<int> tris, bool decal)
    {
        var m = new MeshOut { Flag = flag };
        var groups = decal
            ? tris.GroupBy(t => (s.Tex[t], s.Order[t])).OrderBy(g => g.Key.Item2).Select(g => (tex: g.Key.Item1, order: g.Key.Item2, l: g.ToList())).ToList()
            : tris.GroupBy(t => s.Tex[t]).OrderBy(g => g.Key).Select(g => (tex: g.Key, order: 0, l: g.ToList())).ToList();
        if (decal)
        {
            // neighbours in the order with the same picture share a strip
            var j = new List<(uint tex, int order, List<int> l)>();
            foreach (var g in groups) { if (j.Count > 0 && j[^1].tex == g.tex) j[^1].l.AddRange(g.l); else j.Add(g); }
            groups = j;
        }
        Span<int> c = stackalloc int[3];
        foreach (var (tex, order, list) in groups)
        {
            var uv = NearZero(s, list);
            var id = new Dictionary<Vtx, int>(); var V = new List<Vtx>(); var T = new List<(int, int, int)>();
            for (int q = 0; q < list.Count; q++)
            {
                int t = list[q]; c.Clear();
                for (int k = 0; k < 3; k++)
                {
                    int i = 3 * t + k; var p = s.P[i]; var n = s.N[i].LengthSquared() > 1e-9f ? Vector3.Normalize(s.N[i]) : Vector3.UnitY;
                    n = new(MathF.Round(n.X * 100) / 100, MathF.Round(n.Y * 100) / 100, MathF.Round(n.Z * 100) / 100); n = Vector3.Normalize(n);
                    var col = (flag & 0x40) != 0 && s.C != null ? s.C[i] * 128 : new Vector3(255);
                    if ((flag & 0x40) != 0) n = Vector3.UnitY;
                    var v = new Vtx((int)MathF.Round(p.X), (int)MathF.Round(p.Y), (int)MathF.Round(p.Z), (short)MathF.Round(n.X * 16384), (short)MathF.Round(n.Y * 16384), (short)MathF.Round(n.Z * 16384),
                        (int)Math.Round(Math.Round(uv[3 * q + k].X, 3) * 4096), (int)Math.Round(Math.Round(uv[3 * q + k].Y, 3) * 4096),
                        (byte)Math.Clamp(col.X, 0, 255), (byte)Math.Clamp(col.Y, 0, 255), (byte)Math.Clamp(col.Z, 0, 255), (byte)Math.Clamp(MathF.Round(s.A[i]), 0, 255));
                    if (!id.TryGetValue(v, out c[k])) { id[v] = c[k] = V.Count; V.Add(v); }
                }
                if (c[0] != c[1] && c[1] != c[2] && c[0] != c[2]) T.Add((c[0], c[1], c[2]));
            }
            if (T.Count == 0) continue;
            var strips = Stripify(T); strips.Sort((a, b) => b.Count.CompareTo(a.Count));
            var part = new List<List<int>>(); int len = 0;
            void Close()
            {
                if (part.Count == 0) return;
                m.Strips.Add(new Strip { Tex = tex, Order = order, V = Join(part).Select(i => V[i]).ToList() });
                part = []; len = 0;
            }
            foreach (var q in strips) { if (len + q.Count > 4000) Close(); part.Add(q); len += q.Count + 2; }
            Close();
        }
        return m;
    }

    static Vector2[] NearZero(Soup s, List<int> list)
    {
        var o = new Vector2[3 * list.Count];
        for (int q = 0; q < list.Count; q++) for (int k = 0; k < 3; k++) o[3 * q + k] = s.UV[3 * list[q] + k];
        for (int ax = 0; ax < 2; ax++)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var v in o) { float x = ax == 0 ? v.X : v.Y; lo = Math.Min(lo, x); hi = Math.Max(hi, x); }
            float all = MathF.Floor(lo + 1e-4f); bool one = hi - all <= 15.9f;
            for (int q = 0; q < list.Count; q++)
            {
                float a = ax == 0 ? o[3 * q].X : o[3 * q].Y, b = ax == 0 ? o[3 * q + 1].X : o[3 * q + 1].Y, c = ax == 0 ? o[3 * q + 2].X : o[3 * q + 2].Y;
                float d = one ? all : MathF.Floor(Math.Min(a, Math.Min(b, c)) + 1e-4f);
                for (int k = 0; k < 3; k++) { ref var v = ref o[3 * q + k]; if (ax == 0) v.X = Math.Max(0, v.X - d); else v.Y = Math.Max(0, v.Y - d); }
            }
        }
        return o;
    }

    static List<List<int>> Stripify(List<(int a, int b, int c)> T)
    {
        var edge = new Dictionary<(int, int), List<int>>();
        static (int, int) E(int a, int b) => a < b ? (a, b) : (b, a);
        for (int i = 0; i < T.Count; i++)
            foreach (var e in new[] { E(T[i].a, T[i].b), E(T[i].b, T[i].c), E(T[i].c, T[i].a) }) { if (!edge.TryGetValue(e, out var l)) edge[e] = l = []; l.Add(i); }
        var used = new bool[T.Count];
        int Free(int i) { int n = 0; foreach (var e in new[] { E(T[i].a, T[i].b), E(T[i].b, T[i].c), E(T[i].c, T[i].a) }) foreach (var j in edge[e]) if (j != i && !used[j]) n++; return n; }
        (List<int>, List<int>) Run(int i, int a, int b, int c)
        {
            var s = new List<int> { a, b, c }; var seen = new List<int> { i }; var set = new HashSet<int> { i };
            while (edge.TryGetValue(E(s[^2], s[^1]), out var l))
            {
                int next = -1, v = 0;
                foreach (var j in l)
                {
                    if (used[j] || set.Contains(j)) continue;
                    var t = T[j]; int w = t.a != s[^2] && t.a != s[^1] ? t.a : t.b != s[^2] && t.b != s[^1] ? t.b : t.c;
                    if (w == s[^1] || w == s[^2]) continue;
                    next = j; v = w; break;
                }
                if (next < 0) break;
                set.Add(next); seen.Add(next); s.Add(v);
            }
            return (s, seen);
        }
        var h = new PriorityQueue<int, (int, int)>();
        for (int i = 0; i < T.Count; i++) h.Enqueue(i, (Free(i), i));
        var outp = new List<List<int>>();
        while (h.TryDequeue(out var i, out var pr))
        {
            if (used[i]) continue;
            int g = Free(i); if (g != pr.Item1) { h.Enqueue(i, (g, i)); continue; }
            var (a, b, c) = T[i]; (List<int>, List<int>)? best = null;
            foreach (var (x, y, z) in new[] { (a, b, c), (b, c, a), (c, a, b), (b, a, c), (c, b, a), (a, c, b) }) { var r = Run(i, x, y, z); if (best == null || r.Item1.Count > best.Value.Item1.Count) best = r; }
            foreach (var j in best!.Value.Item2) used[j] = true;
            outp.Add(best.Value.Item1);
        }
        return outp;
    }

    /// <summary>One strip out of many: chained on a common corner when there is one, else by two repeated corners. Both sides are drawn, so the turn does not matter.</summary>
    static List<int> Join(List<List<int>> strips)
    {
        if (strips.Count == 1) return strips[0];
        static IEnumerable<int[]> Turns(List<int> s)
        {
            var a = s.ToArray(); yield return a; yield return a.Reverse().ToArray();
            if (a.Length == 4) { yield return [a[0], a[2], a[1], a[3]]; yield return [a[3], a[1], a[2], a[0]]; }
            if (a.Length == 3) { yield return [a[1], a[2], a[0]]; yield return [a[2], a[0], a[1]]; yield return [a[0], a[2], a[1]]; yield return [a[1], a[0], a[2]]; }
        }
        var at = new Dictionary<int, List<(int, int[])>>();
        for (int i = 0; i < strips.Count; i++) foreach (var r in Turns(strips[i])) { if (!at.TryGetValue(r[0], out var l)) at[r[0]] = l = []; l.Add((i, r)); }
        var used = new bool[strips.Count]; var s = new List<int>(strips[0]); used[0] = true; int p = 0;
        while (true)
        {
            int nx = -1; int[]? nr = null;
            if (at.TryGetValue(s[^1], out var c))
                foreach (var (i, r) in c)
                {
                    if (used[i]) continue;
                    bool on = at.TryGetValue(r[^1], out var d) && d.Any(x => !used[x.Item1] && x.Item1 != i);
                    if (nx < 0 || on) { nx = i; nr = r; if (on) break; }
                }
            if (nx >= 0) { used[nx] = true; s.AddRange(nr!); continue; }
            while (p < strips.Count && used[p]) p++;
            if (p == strips.Count) return s;
            used[p] = true; s.Add(s[^1]); s.Add(strips[p][0]); s.AddRange(strips[p]);
        }
    }

    static Result Encode(List<MeshOut> M, uint name)
    {
        int nm = M.Count; var texs = new List<uint>(); var ti = new Dictionary<uint, int>();
        foreach (var m in M) foreach (var s in m.Strips) if (ti.TryAdd(s.Tex, texs.Count)) texs.Add(s.Tex);
        int o = 0x60 + 0x50 * nm; var so = new int[nm];
        for (int i = 0; i < nm; i++) { so[i] = o; o += (12 * M[i].Strips.Count + 15) & ~15; }
        int mats = o, aux = (mats + 24 * texs.Count + 15) & ~15, body = (aux + 16 + 63) & ~63;
        var head = new Buf(body); var w = new Buf(); var boxes = new List<(V3, V3)[]>();
        var all = Box.Empty; int corners = 0, steps = 0, nstrips = 0;
        for (int i = 0; i < nm; i++)
        {
            var m = M[i]; var bx = Box.Empty;
            foreach (var s in m.Strips) foreach (var v in s.V) bx.Add(new V3(v.X, v.Y, v.Z));
            all.Add(bx); var c = bx.Center.Round;
            if ((bx.Hi - c).MaxPart > 32767 || (c - bx.Lo).MaxPart > 32767) throw new TooLong();
            var num = new Dictionary<Vtx, int>(); var V = new List<Vtx>(); var idx = new List<List<int>>();
            foreach (var s in m.Strips) { var l = new List<int>(); foreach (var v in s.V) { if (!num.TryGetValue(v, out var k)) { num[v] = k = V.Count; V.Add(v); } l.Add(k); } idx.Add(l); }
            if (V.Count > 65535) throw new InvalidOperationException("too many corners in one cell");
            w.Pad(16); int vb = body + w.Length;
            foreach (var v in V) ((m.Flag & 4) != 0 ? w.U16(v.U).U16(v.V).U8(v.R).U8(v.G).U8(v.B).U8(v.A) : w.U16(v.U).U16(v.V)).U16(v.Nx).U16(v.Ny).U16(v.Nz).U16(v.X - (int)c.X).U16(v.Y - (int)c.Y).U16(v.Z - (int)c.Z);
            var sb = new (V3, V3)[m.Strips.Count];
            for (int k = 0; k < m.Strips.Count; k++)
            {
                w.Pad(4); int q = so[i] + 12 * k;
                head.Set16(q + 2, idx[k].Count); head.Set32(q + 4, body + w.Length); head.Set32(q + 8, mats + 24 * ti[m.Strips[k].Tex]);
                foreach (var x in idx[k]) w.U16(x);
                var b = Box.Empty; foreach (var v in m.Strips[k].V) b.Add(new V3(v.X, v.Y, v.Z)); sb[k] = (b.Lo - V3.One, b.Hi + V3.One); steps += idx[k].Count; nstrips++;
            }
            boxes.Add(sb); corners += V.Count; int h = 0x60 + 0x50 * i;
            head.Set32(h, Group); head.Set32(h + 4, m.Flag); head.Set32(h + 8, m.Strips.Count); head.Set32(h + 12, so[i]); head.Set32(h + 16, vb); head.Set32(h + 20, aux); head.Set32(h + 24, V.Count);
            head.SetVec(h + 32, bx.Hi); head.SetVec(h + 48, bx.Lo); head.SetVec(h + 64, c); head.SetF(h + 76, 1);
        }
        w.Pad(16);
        head.Set32(0, 0x2050444D); head.Set32(8, 1); head.Set32(12, nm); head.Set32(16, name); head.Set32(24, 0x50); head.Set32(28, 0x60); head.SetF(32, 1);
        head.SetVec(0x30, all.Hi); head.SetF(0x3C, 1); head.SetVec(0x40, all.Lo); head.SetF(0x4C, 1); head.Set32(0x50, Group); head.Set32(0x58, 0xFFFFFFFF);
        for (int i = 0; i < texs.Count; i++) { int q = mats + 24 * i; head.Set32(q, texs[i]); head.Set32(q + 4, 0x101); head.Set32(q + 8, uint.MaxValue); head.Set32(q + 12, uint.MaxValue); head.Set32(q + 16, 0xFF000000); }
        head.Add(w.Span);
        return new(head.ToArray(), Boxes(boxes), nm, nstrips, corners, steps);
    }

    /// <summary>.mdpb: a box a strip, for the culling.</summary>
    static byte[] Boxes(List<(V3 lo, V3 hi)[]> b)
    {
        int nm = b.Count, a = 16 + 8 * nm, total = b.Sum(x => x.Length), e = (a + 8 * total + 15) & ~15, k = 0;
        var w = new Buf(); w.U32(0xABCDEF).I32(0x10).I32(nm).I32(0x10);
        foreach (var x in b) { w.I32(x.Length).I32(a + 8 * k); k += x.Length; }
        for (int i = 0; i < total; i++) w.U32(0x00020001).I32(e + 32 * i);
        w.Pad(16);
        foreach (var x in b) foreach (var (lo, hi) in x) w.Vec(lo).F32(1).Vec(hi).F32(1);
        return w.ToArray();
    }
}
