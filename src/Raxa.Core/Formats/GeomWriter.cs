// SPDX-License-Identifier: GPL-2.0-or-later
namespace Raxa.Core.Formats;

public sealed partial class Geom
{
    public sealed class BuildOptions
    {
        public int Cell = 7000, LeafMax = 12, MaxChain = 6720, MaxSize = 1310720;
        public double Warp = 20, MaxExtent = 60000;
        public Grid? Grid;
        /// <summary>The cells noted in the faces are cells of this grid.</summary>
        public bool CellsKnown;
        /// <summary>Soldier routes; null = as in the base file.</summary>
        public IReadOnlyList<ColRoute>? Paths;
        public List<string> Log = [];
        /// <summary>For one map: grid and routes of it must not stay for the next one. The log is shared.</summary>
        public BuildOptions Copy() => (BuildOptions)MemberwiseClone();
    }

    readonly record struct FaceIn(V3[] V, V3 N, uint Mat, uint Hash, V3 Lo, V3 Hi, HashSet<int>? Cells);
    readonly record struct Rec(short X, short Y, short Z, short W);
    sealed record Desc(byte Type, int Count, byte[] Bytes, int Tail, uint Sig);

    /// <summary>
    /// New file from this one: its named places, routes and moving things stay, the rest comes from the lists.
    /// places: new positions of named places.
    /// </summary>
    public byte[] Build(IReadOnlyList<ColFace> faces, IReadOnlyList<ColZone> zones, IReadOnlyList<ColCorner> corners, IReadOnlyList<ColLine> lines, IReadOnlyList<uint> sounds, IReadOnlyList<ColPlace>? places = null, BuildOptions? opt = null)
    {
        opt ??= new();
        if (Chunk(6).size == 0) throw new GeomException("the base file has no named places");
        if (sounds.Count > 15 || sounds.Contains(0u)) throw new GeomException("a map takes up to 15 step sounds");
        foreach (var g in corners.GroupBy(c => c.Id).Where(g => g.Count() > 1).Take(4)) opt.Log.Add(Tr.T("corner number {0} is used {1} times", g.Key.ToString("x"), g.Count()));
        var F = Clean(faces, opt); if (F.Count == 0) throw new GeomException("the map has no collision");
        V3 bas; int[] step, n; bool own = opt.Grid != null && (opt.CellsKnown || opt.Grid == Cells);
        if (opt.Grid is { } gr && Fits(F, gr)) (bas, step, n) = (gr.Base, gr.Step, gr.N); else { (bas, step, n) = Plan(F, corners, opt.Cell); own = false; }
        int c1 = 0; byte[] grid = [];
        for (int pass = 0; pass < 2; pass++)
        {
            grid = GridBytes(Encode(F, zones, corners, bas, step, n, c1, opt, own), bas, step, n, sounds);
            if (_objects.Count == 0 || c1 == 0x70 + grid.Length) break;
            c1 = 0x70 + grid.Length;
        }
        var order = new List<int> { 0 }; if (Chunk(1).size > 0) order.Add(1); order.AddRange([5, 6, 7]);
        var parts = new List<byte[]> { grid }; var offs = new List<int> { 0x70 }; int pos = 0x70 + grid.Length;
        foreach (var t in order.Skip(1))
        {
            var b = new Buf(); offs.Add(pos);
            b.Add(t switch { 1 => MovedObjects(pos), 5 => LineBytes(lines), 6 => TreeBytes(pos, places), _ => opt.Paths != null ? PathBytes(opt.Paths, pos) : Routes(pos) }); b.Pad(16); parts.Add(b.ToArray()); pos += b.Length;
        }
        var w = new Buf(); w.U32(Magic).I32(pos).I32(order.Count);
        for (int i = 0; i < order.Count; i++) w.U16(order[i]).U16(0).I32(parts[i].Length).I32(offs[i]);
        w.Zero(0x70 - w.Length); foreach (var p in parts) w.Add(p);
        if (F.Count > 2500) opt.Log.Add(Tr.T("{0} faces over the 2500 that the game opens at load: they work, only slower", F.Count - 2500));
        opt.Log.Add(Tr.T("{0} faces, {1} zones, {2} corners, {3} bytes", F.Count, zones.Count, corners.Count, w.Length));
        if (w.Length > opt.MaxSize) throw new GeomException("the collision file has {0} bytes, the limit is {1}: use fewer faces", w.Length, opt.MaxSize);
        return w.ToArray();
    }

    /// <summary>The grid a set of faces gets.</summary>
    public Grid PlanFor(IReadOnlyList<ColFace> faces, int cell) { var (b, s, n) = Plan(Clean(faces, new()), [], cell); return new Grid { Base = b, Step = s, N = n }; }
    /// <summary>The grid that the file will get: the wanted one when all faces fit into it.</summary>
    public Grid GridFor(IReadOnlyList<ColFace> faces, BuildOptions opt) => opt.Grid is { } g && Fits(Clean(faces, new()), g) ? g : PlanFor(faces, opt.Cell);

    /// <summary>A file with nothing but named places, as a start without a stock stage.</summary>
    public static Geom Blank(IEnumerable<ColPlace> places)
    {
        var l = places.ToList(); var w = new Buf(); w.U32(Magic).I32(0).I32(2).U16(0).U16(0).I32(0).I32(0x70).U16(6).U16(0).I32(0).I32(0); w.Zero(0x70 - w.Length);
        // one empty cell
        w.Vec(new(-3500, -3500, -3500)).I32(0xB0).U16(7000).U16(7000).I32(7000).U16(1).U16(1).I32(1).I32(1).U16(8).U16(6).I32(0xA0).I32(0xB0).U16(0x7FFF).U32(uint.MaxValue).Zero(10).Zero(64); int at = w.Length;
        // the root and its children in a row, each: next, child, name, layout, place, angles
        w.I32(0).I32(l.Count > 0 ? at + 16 : 0).U32(0x7D42B6).U32(0);
        for (int i = 0; i < l.Count; i++) { int o = w.Length; bool y = l[i].Yaw != null; w.I32(i + 1 < l.Count ? o + (y ? 48 : 32) : 0).I32(0).U32(l[i].Name).U32(y ? 2u | 4u << 10 : 2u).Vec(l[i].Pos).I32(0); if (y) w.U16(0).U16(l[i].Yaw!.Value).U16(0).U16(0x1E26).Zero(8); }
        w.Set32(16, at - 0x70); w.Set32(28, w.Length - at); w.Set32(32, at); w.Set32(4, w.Length); return new Geom(w.ToArray());
    }

    /// <summary>The same file with some named places moved, nothing else changed.</summary>
    public byte[] WithPlaces(IReadOnlyList<ColPlace> places, IReadOnlyList<ColRoute>? paths = null)
    {
        var (off, size) = Chunk(6); var b = TreeBytes(off, places); int delta = b.Length - size; var w = new Buf(); w.Add(Data.AsSpan(0, off)).Add(b); int grown = -1;
        foreach (var (t, sz, o) in _chunks.OrderBy(c => c.off)) if (o > off) { w.Zero(o + delta - w.Length); if (t is 0 or 1) throw new GeomException("unknown layout"); if (t == 7 && paths != null) { var b7 = PathBytes(paths, o + delta); w.Add(b7); grown = b7.Length; } else w.Add(t == 7 ? Routes(o + delta) : Data.AsSpan(o, sz)); }
        for (int k = 0; k < _chunks.Count; k++) { var (t, _, o) = _chunks[k]; if (t == 6) w.Set32(16 + 12 * k, b.Length); else if (o > off) w.Set32(20 + 12 * k, o + delta); if (t == 7 && grown >= 0) w.Set32(16 + 12 * k, grown); }
        w.Set32(4, w.Length); return w.ToArray();
    }

    static bool Fits(List<FaceIn> F, Grid g)
    {
        var hi = g.Base + new V3((double)g.Step[0] * g.N[0], (double)g.Step[1] * g.N[1], (double)g.Step[2] * g.N[2]);
        return F.All(f => f.Lo.X >= g.Base.X - 1 && f.Lo.Y >= g.Base.Y - 1 && f.Lo.Z >= g.Base.Z - 1 && f.Hi.X <= hi.X + 1 && f.Hi.Y <= hi.Y + 1 && f.Hi.Z <= hi.Z + 1);
    }

    static (V3, int[], int[]) Plan(List<FaceIn> F, IReadOnlyList<ColCorner> corners, int cell)
    {
        var b = Box.Empty; foreach (var f in F) { b.Add(f.Lo); b.Add(f.Hi); }
        foreach (var c in corners) { b.Add(c.Center - c.Half); b.Add(c.Center + c.Half); }
        var lo = b.Lo - V3.One * 2; var hi = b.Hi + V3.One * 2; var bas = new V3(Math.Floor(lo.X / 500) * 500, Math.Floor(lo.Y / 500) * 500, Math.Floor(lo.Z / 500) * 500); var n = new int[3];
        for (int i = 0; i < 3; i++) { n[i] = Math.Max(1, (int)Math.Ceiling((hi[i] - bas[i]) / cell)); double spare = bas[i] + (double)n[i] * cell - hi[i]; bas = bas.With(i, bas[i] - Math.Floor(Math.Max(spare, 0) / 1000) * 500); }
        return (bas, [cell, cell, cell], n);
    }

    static bool GoodQuad(V3[] v, double tol)
    {
        var a = V3.Newell(v); double L = a.Length; if (L < 1) return true; var n = a / L; var c = (v[0] + v[1] + v[2] + v[3]) / 4;
        if (v.Any(p => Math.Abs((p - c).Dot(n)) > tol)) return false;
        for (int i = 0; i < 4; i++) if ((v[(i + 1) % 4] - v[i]).Cross(v[(i + 2) % 4] - v[(i + 1) % 4]).Dot(n) < -1e-3 * L) return false;
        return true;
    }

    static List<V3[]> Halve(V3[] v, int ax)
    {
        double m = (v.Min(p => p[ax]) + v.Max(p => p[ax])) / 2; var r = new List<V3[]>();
        foreach (int s in new[] { 1, -1 })
        {
            var p = new List<V3>();
            for (int i = 0; i < v.Length; i++) { var a = v[i]; var b = v[(i + 1) % v.Length]; double da = s * (a[ax] - m), db = s * (b[ax] - m); if (da <= 0) p.Add(a); if (da * db < 0) p.Add(a + (b - a) * (da / (da - db))); }
            if (p.Count <= 4) r.Add([.. p]); else { r.Add([p[0], p[1], p[2], p[3]]); r.Add([p[0], .. p.Skip(3)]); }
        }
        return r;
    }

    static List<FaceIn> Clean(IReadOnlyList<ColFace> faces, BuildOptions opt)
    {
        var o = new List<FaceIn>(); var seen = new HashSet<string>(); int bent = 0, halved = 0, flat = 0, twice = 0;
        foreach (var f in faces)
        {
            if (f.V.Length is not (3 or 4) || f.V.Any(p => !double.IsFinite(p.X + p.Y + p.Z))) throw new GeomException("a face needs 3 or 4 corners");
            var stack = new Stack<(V3[], V3?)>();
            if (f.V.Length == 4 && f.Normal == null && !GoodQuad(f.V, opt.Warp))
            {
                var v = f.V; var n = V3.Newell(v); V3[][] a = [[v[0], v[1], v[2]], [v[0], v[2], v[3]]], b = [[v[1], v[2], v[3]], [v[1], v[3], v[0]]];
                foreach (var t in a.Min(t => V3.Newell(t).Dot(n)) >= b.Min(t => V3.Newell(t).Dot(n)) ? a : b) stack.Push((t, null)); bent++;
            }
            else stack.Push((f.V, f.Normal));
            while (stack.TryPop(out var x))
            {
                var (w, nr) = x; var bx = Box.Empty; foreach (var p in w) bx.Add(p); var e = bx.Size;
                if (e.MaxPart > opt.MaxExtent) { foreach (var t in Halve(w, e.X == e.MaxPart ? 0 : e.Y == e.MaxPart ? 1 : 2)) if (t.Length >= 3) stack.Push((t, nr)); halved++; continue; }
                var n = nr ?? V3.Zero; if (nr == null) { var a = V3.Newell(w); if (a.Length < 1) { flat++; continue; } n = a.Unit; }
                var key = string.Join(',', w.Select(p => $"{p.X:0},{p.Y:0},{p.Z:0}")) + $"/{f.Mat}/{f.Hash}"; if (!seen.Add(key) && f.Cells == null) { twice++; continue; }
                o.Add(new(w, n, f.Mat, f.Hash, bx.Lo, bx.Hi, w == f.V ? f.Cells : null));
            }
        }
        if (bent > 0) opt.Log.Add(Tr.T("{0} bent faces cut into triangles", bent)); if (halved > 0) opt.Log.Add(Tr.T("{0} long faces halved", halved)); if (flat > 0) opt.Log.Add(Tr.T("{0} faces without area left out", flat)); if (twice > 0) opt.Log.Add(Tr.T("{0} double faces left out", twice));
        return o;
    }

    static bool TriMeets(V3 a, V3 b, V3 c, V3 m, V3 h)
    {
        a -= m; b -= m; c -= m; Span<V3> e = [b - a, c - b, a - c]; var n = e[0].Cross(e[1]);
        for (int i = 0; i < 3; i++)
            for (int k = 0; k < 3; k++)
            {
                var L = k == 0 ? new V3(0, -e[i].Z, e[i].Y) : k == 1 ? new V3(e[i].Z, 0, -e[i].X) : new V3(-e[i].Y, e[i].X, 0);
                double p = a.Dot(L), q = b.Dot(L), s = c.Dot(L), r = L.Abs.Dot(h) + 1e-6; if (Math.Min(p, Math.Min(q, s)) > r || Math.Max(p, Math.Max(q, s)) < -r) return false;
            }
        if (Math.Abs(a.Dot(n)) > n.Abs.Dot(h) * (1 + 1e-9)) return false;
        var lo = a.Min(b).Min(c); var hi = a.Max(b).Max(c); return lo.X <= h.X && lo.Y <= h.Y && lo.Z <= h.Z && hi.X >= -h.X && hi.Y >= -h.Y && hi.Z >= -h.Z;
    }

    static List<int> BoxCells(V3 lo, V3 hi, V3 bas, int[] st, int[] n)
    {
        int[] a = new int[3], b = new int[3]; for (int i = 0; i < 3; i++) { a[i] = (int)Math.Max(Math.Floor((lo[i] - bas[i]) / st[i]), 0); b[i] = (int)Math.Min(Math.Floor((hi[i] - bas[i]) / st[i]), n[i] - 1); }
        var l = new List<int>(); for (int y = a[1]; y <= b[1]; y++) for (int z = a[2]; z <= b[2]; z++) for (int x = a[0]; x <= b[0]; x++) l.Add(x + n[0] * (z + n[2] * y)); return l;
    }

    static List<int> FaceCells(FaceIn f, V3 bas, int[] st, int[] n)
    {
        var l = BoxCells(f.Lo - V3.One, f.Hi + V3.One, bas, st, n); if (l.Count < 2) return l;
        var h = new V3(st[0], st[1], st[2]) / 2 + V3.One;
        return l.Where(k => { var c = bas + new V3(st[0] * (k % n[0] + .5), st[1] * (k / (n[0] * n[2]) + .5), st[2] * (k / n[0] % n[2] + .5)); return TriMeets(f.V[0], f.V[1], f.V[2], c, h) || f.V.Length == 4 && TriMeets(f.V[0], f.V[2], f.V[3], c, h); }).ToList();
    }

    sealed record Item(int I, Rec[] Loc, Rec Nrm, V3 Org);

    List<(int, List<Desc>)> Encode(List<FaceIn> F, IReadOnlyList<ColZone> zones, IReadOnlyList<ColCorner> corners, V3 bas, int[] st, int[] n, int c1, BuildOptions opt, bool own)
    {
        var per = new SortedDictionary<int, (List<int> f, List<int> z, List<int> c, List<int> o)>();
        (List<int> f, List<int> z, List<int> c, List<int> o) P(int k) { if (!per.TryGetValue(k, out var v)) per[k] = v = ([], [], [], []); return v; }
        for (int i = 0; i < F.Count; i++) { var cs = own && F[i].Cells is { } fc ? [.. fc.Order()] : FaceCells(F[i], bas, st, n); if (cs.Count == 0) throw new GeomException("a collision face lies outside the grid"); foreach (var k in cs) P(k).f.Add(i); }
        for (int i = 0; i < zones.Count; i++) { var (a, b) = ZoneBounds(zones[i]); foreach (var k in own && zones[i].Cells is { } zc ? [.. zc.Order()] : BoxCells(a, b, bas, st, n)) P(k).z.Add(i); }
        for (int i = 0; i < corners.Count; i++) { var (a, b) = CornerBounds(corners[i]); foreach (var k in own && corners[i].Cells is { } cc ? [.. cc.Order()] : BoxCells(a, b, bas, st, n)) P(k).c.Add(i); }
        for (int i = 0; i < _objects.Count; i++) { var (a, b) = ObjBounds(_objects[i]); foreach (var k in own && !opt.CellsKnown ? [.. _objects[i].Cells.Order()] : BoxCells(a, b, bas, st, n)) P(k).o.Add(i); }
        var zn = zones.Select(ZoneNode).ToArray(); var cn = corners.Select(CornerNode).ToArray(); var on = _objects.Select(o => ObjNode(o, c1)).ToArray();
        var res = new List<(int, List<Desc>)>(); int total = n[0] * n[1] * n[2];
        foreach (var (k, (fs, zs, cs, os)) in per)
        {
            var org = bas + new V3((double)st[0] * (k % n[0]), (double)st[1] * (k / (n[0] * n[2])), (double)st[2] * (k / n[0] % n[2])); org = new((float)org.X, (float)org.Y, (float)org.Z);
            var ds = new List<Desc>(); var groups = new Dictionary<uint, List<Item>>(); var gorder = new List<uint>();
            foreach (var i in fs)
            {
                var f = F[i]; var o = org; bool Far(V3 q) => f.V.Any(p => (p - q).Round.Abs.MaxPart > 32767);
                if (Far(o)) { o = ((f.Lo + f.Hi) / 2000).Round * 1000; if (Far(o)) throw new GeomException("a collision face is too large"); }
                var loc = f.V.Select(p => { var q = (p - o).Round; return new Rec((short)q.X, (short)q.Y, (short)q.Z, 1); }).ToList(); if (loc.Count == 3) loc.Add(loc[0]);
                var nr = (f.N * 32000).Round; if (!groups.TryGetValue(f.Hash, out var l)) { groups[f.Hash] = l = []; gorder.Add(f.Hash); }
                l.Add(new(i, [.. loc], new((short)nr.X, (short)nr.Y, (short)nr.Z, 32000), o));
            }
            var leaves = gorder.SelectMany(h => SplitLeaves(groups[h], F, opt.LeafMax).Select(p => (h, p: p.OrderBy(x => x.I).ToList()))).OrderBy(p => p.p[0].I).ToList();
            var typed = new List<Desc>();
            if (os.Count > 0) { var (b, c, t) = Link(os.Select(i => on[i]).ToList(), 0); typed.Add(new(0x10, c, b, t, os.Aggregate(0u, (m, i) => m | _objects[i].Mat))); }
            if (leaves.Count > 0) foreach (var run in Runs(leaves, opt.MaxChain)) typed.Add(FaceChain(run, F));
            Close(ds, typed);
            foreach (var (typ, idx, nodes, cut) in new[] { (0x20, zs, zn, 0), (0x40, cs, cn, 8) })
            {
                typed = [];
                foreach (var ch in idx.Chunk(60)) { var (b, c, t) = Link(ch.Select(i => nodes[i]).ToList(), cut); typed.Add(new((byte)typ, c, b, t, ch.Aggregate(0u, (m, i) => m | BitConverter.ToUInt32(nodes[i], 0x24)))); }
                Close(ds, typed);
            }
            res.Add((k, ds));
        }
        return res;
        static void Close(List<Desc> d, List<Desc> t) { for (int i = 0; i < t.Count; i++) d.Add(i == t.Count - 1 ? t[i] with { Type = (byte)(t[i].Type | 1) } : t[i]); }
    }

    static IEnumerable<List<Item>> SplitLeaves(List<Item> l, List<FaceIn> F, int cap)
    {
        if (l.Count <= cap) { yield return l; yield break; }
        var b = Box.Empty; foreach (var x in l) b.Add((F[x.I].Lo + F[x.I].Hi) / 2); var s = b.Size; int ax = s.X == s.MaxPart ? 0 : s.Y == s.MaxPart ? 1 : 2;
        var o = l.Select((x, i) => (x, i)).OrderBy(x => (F[x.x.I].Lo[ax] + F[x.x.I].Hi[ax]) / 2).ThenBy(x => x.i).Select(x => x.x).ToList(); int parts = (l.Count + cap - 1) / cap, cut = l.Count * (parts / 2) / parts;
        foreach (var x in SplitLeaves(o[..cut], F, cap)) yield return x; foreach (var x in SplitLeaves(o[cut..], F, cap)) yield return x;
    }

    static IEnumerable<List<(uint h, List<Item> p)>> Runs(List<(uint h, List<Item> p)> L, int limit)
    {
        var cur = new List<(uint, List<Item>)>(); var recs = new HashSet<Rec>(); var orig = new HashSet<V3>(); int n = 0;
        foreach (var leaf in L)
        {
            var r = leaf.p.SelectMany(f => f.Loc.Append(f.Nrm)).ToHashSet(); var o = leaf.p.Select(f => f.Org).ToHashSet(); int ln = 0x40 + ((0x18 + 16 * leaf.p.Count + 15) & ~15);
            if (cur.Count > 0 && (n + ln + 8 * recs.Union(r).Count() + 16 * orig.Union(o).Count() > limit || 2 * cur.Count + 2 > 254)) { yield return cur; cur = []; recs = []; orig = []; n = 0; }
            cur.Add(leaf); recs.UnionWith(r); orig.UnionWith(o); n += ln;
        }
        yield return cur;
    }

    static Desc FaceChain(List<(uint h, List<Item> p)> leaves, List<FaceIn> F)
    {
        bool single = leaves.Count == 1; int bx = single ? 0 : 0x40; var at = new List<int>(); int size = 0;
        foreach (var (_, p) in leaves) { at.Add(size); size += bx + ((0x18 + 16 * p.Count + 15) & ~15); }
        var w = new Buf(size); var pool = new Buf(); var where = new Dictionary<Rec, int>(); var orig = new Dictionary<V3, int>(); var recs = new List<(int at, int[] idx, V3 org, uint mat)>(); uint all = 0;
        for (int k = 0; k < leaves.Count; k++)
        {
            var (h, p) = leaves[k]; int la = at[k] + bx; w.Set32(la, (uint)p.Count << 24 | LEAF); w.Set32(la + 16, h); uint mats = 0; var b = Box.Empty;
            for (int s = 0; s < p.Count; s++)
            {
                var f = F[p[s].I]; mats |= f.Mat; b.Add(f.Lo); b.Add(f.Hi); var idx = new int[5]; int c = 0;
                foreach (var r in p[s].Loc.Append(p[s].Nrm)) { if (!where.TryGetValue(r, out var q)) { where[r] = q = pool.Length; pool.U16(r.X).U16(r.Y).U16(r.Z).U16(r.W); } idx[c++] = q; }
                orig.TryAdd(p[s].Org, 16 * orig.Count); recs.Add((la + 0x18 + 16 * s, idx, p[s].Org, f.Mat));
            }
            all |= mats;
            if (single) continue;
            int a = at[k]; w.Set32(a, 0x01000000 | BOX); w.Set32(a + 4, k == leaves.Count - 1 ? 0 : (at[k + 1] - a) / 16); w.Set32(a + 8, k == 0 ? 0 : (at[k - 1] - a) / 16); w.Set32(a + 12, 4);
            w.SetVec(a + 0x18, b.Size / 2 + V3.One * 100); w.Set32(a + 0x24, mats & 0xFFFFFF); w.SetVec(a + 0x28, b.Center);
        }
        foreach (var (a, idx, org, mat) in recs)
        {
            ulong b = 4UL << 60; for (int i = 0; i < 6; i++) { int t = (size + (i < 5 ? idx[i] : pool.Length + orig[org]) - a) / 8; if (t > 1023) throw new GeomException("there is too much collision in one spot"); b |= (ulong)t << (10 * i); }
            w.Set64(a, b); w.Set32(a + 12, mat);
        }
        w.Add(pool.Span); foreach (var o in orig.Keys) w.Vec(o).F32(2);
        return new(0x10, (single ? 1 : 2) * leaves.Count, w.ToArray(), at[^1] / 16, all & 0xFFFFFF);
    }

    static (byte[], int, int) Link(List<byte[]> blobs, int cut)
    {
        var w = new Buf(); int prev = 0, tail = 0;
        for (int k = 0; k < blobs.Count; k++) { int o = w.Length, l = blobs[k].Length / 16; w.Add(blobs[k]); w.Set32(o + 4, k == blobs.Count - 1 ? 0 : l); w.Set32(o + 8, -prev); prev = l; tail = o / 16; }
        return (w.Span[..(w.Length - cut)].ToArray(), blobs.Count, tail);
    }

    static V3[]? RotOf(ColZone z)
    {
        if (z.Rot != null) return z.Rot; if (Math.Abs(z.Yaw % 65536) < 1) return null;
        double a = z.Yaw / 65536 * 2 * Math.PI, c = Math.Cos(a), s = Math.Sin(a); return [new(c, 0, -s), V3.Up, new(s, 0, c)];
    }

    static (V3, V3) ZoneBounds(ColZone z)
    {
        var r = RotOf(z); if (r == null) return (z.Center - z.Half, z.Center + z.Half);
        var h = r[0].Abs * z.Half.X + r[1].Abs * z.Half.Y + r[2].Abs * z.Half.Z; return (z.Center - h, z.Center + h);
    }

    static byte[] ZoneNode(ColZone z)
    {
        var w = new Buf(); if (z.Raw != null) return w.U32(z.Flag).Zero(12).Add(z.Raw).ToArray();
        var r = RotOf(z); w.U32(0x01000000 | (r == null ? ZONE : ZONEROT)).Zero(12).U32(z.Id).I32(0).Vec(z.Half).U32(z.Mat);
        if (r == null) return w.Vec(z.Center).Zero(12).ToArray();
        w.Zero(16); foreach (var v in r) w.Vec(v).F32(0); return w.Vec(z.Center).F32(1).Zero(8).ToArray();
    }

    static (V3, V3) CornerBounds(ColCorner c)
    {
        if (c.Raw == null || (c.Flag & 7) != 3) return (c.Center - c.Half, c.Center + c.Half);
        var r = new Bin(c.Raw); var h = V3.Zero; for (int i = 0; i < 3; i++) h += r.Vec(0x28 + 16 * i).Abs * c.Half[i]; return (c.Center - h, c.Center + h);
    }

    static byte[] CornerNode(ColCorner c)
    {
        var w = new Buf(); if (c.Raw != null) return w.U32(c.Flag).Zero(12).Add(c.Raw).Zero(8).ToArray();
        int[] un = [.. new[] { -c.Place.X, -c.Place.Y, -c.Place.Z }.Select(v => (int)Math.Clamp(v, -32768, 32767))]; int[] none = [.. un, .. un], all = [.. c.Dir, .. c.A ?? none, .. c.B ?? none, c.Yaw];
        w.U32(0x01000000 | CORNER).Zero(12).U32(c.Id).I32(0).Vec(c.Half).U32(c.Mat ?? c.Code).Vec(c.Center).I32(0).U32(c.Code).Vec(c.Place); foreach (var v in all) w.U16(v); return w.Zero(8).ToArray();
    }

    static (V3, V3) ObjBounds(Obj o)
    {
        V3 R(int i) => new(o.M[4 * i], o.M[4 * i + 1], o.M[4 * i + 2]); var c = R(0) * o.Center.X + R(1) * o.Center.Y + R(2) * o.Center.Z + R(3); var h = R(0).Abs * o.Half.X + R(1).Abs * o.Half.Y + R(2).Abs * o.Half.Z; return (c - h, c + h);
    }
    static byte[] ObjNode(Obj o, int c1) { var w = new Buf(); w.U32(0x01000000 | OBJECT).Zero(12).U32(o.Id).I32(0).Vec(o.Half).U32(o.Mat).Vec(o.Center).I32(0); foreach (var m in o.M) w.F32(m); return w.I32(c1 + o.Shape).U32(o.W7c).Zero(16).ToArray(); }

    static byte[] GridBytes(List<(int, List<Desc>)> cells, V3 bas, int[] st, int[] n, IReadOnlyList<uint> sounds)
    {
        const int off = 0x70; int nc = n[0] * n[1] * n[2], nd = cells.Sum(c => c.Item2.Count); if (nd >= 0x7FFF) throw new GeomException("the map is too large for its collision grid");
        int radix = off + 0x30, desc = (radix + 6 * nc + 15) & ~15, data = (desc + 24 * nd + 15) & ~15; var R = new Buf(6 * nc); for (int i = 0; i < nc; i++) { R.Set16(6 * i, 0x7FFF); R.Set32(6 * i + 2, uint.MaxValue); }
        var tab = new Buf(); var body = new Buf(); int j = 0;
        foreach (var (k, ds) in cells)
        {
            var nib = Enumerable.Repeat(15, 8).ToArray();
            for (int i = 0; i < ds.Count; i++)
            {
                var d = ds[i]; int t = d.Type >> 4; if (nib[t] == 15) { if (i > 14) throw new GeomException("there is too much collision in one spot"); nib[t] = i; }
                if (d.Bytes.Length > 0x7FFF || d.Count > 255) throw new GeomException("there is too much collision in one spot");
                tab.U8(d.Type).U8(d.Count).U16(d.Bytes.Length).U16(d.Tail).U16(0xFFFF).I32(data + body.Length).Zero(8).U32(d.Sig); body.Add(d.Bytes).Pad(16);
            }
            R.Set16(6 * k, j); uint q = 0; for (int i = 0; i < 8; i++) q |= (uint)nib[i] << (4 * i); R.Set32(6 * k + 2, q); j += ds.Count;
        }
        var w = new Buf(); w.Vec(bas).I32(data + body.Length).U16(st[0]).U16(st[1]).I32(st[2]).U16(n[0]).U16(n[1]).I32(n[2]).I32(1).U16(8).U16(6).I32(radix).I32(desc).Add(R.Span); w.Zero(desc - off - w.Length).Add(tab.Span); w.Zero(data - off - w.Length).Add(body.Span);
        for (int i = 0; i < 16; i++) w.U32(i < sounds.Count ? sounds[i] : 0); while ((off + w.Length) % 16 != 0) w.U8(0); return w.ToArray();
    }

    static byte[] LineBytes(IReadOnlyList<ColLine> lines)
    {
        var w = new Buf();
        foreach (var l in lines)
        {
            w.U32(l.Id >> 24 != 0 ? l.Id : l.Id | 0x02000000).I32(l.Points.Count);
            foreach (var (a, b) in l.Points) { var o = ((a + b) / 2).Round; var p = (a - o).Round; var q = (b - o).Round; if (Math.Max(p.Abs.MaxPart, q.Abs.MaxPart) > 32767) throw new GeomException("a hang line is too long"); w.U16((int)p.X).U16((int)p.Y).U16((int)p.Z).U16((int)q.X).U16((int)q.Y).U16((int)q.Z).I32(0).Vec(o).I32(0); }
        }
        return w.U32(0x07000000).I32(0).Pad(16).ToArray();
    }

    byte[] TreeBytes(int newOff, IReadOnlyList<ColPlace>? places)
    {
        var nodes = Tree(); var want = (places ?? []).ToDictionary(p => p.Name); var blobs = new List<Buf>();
        foreach (var n in nodes)
        {
            var b = new Buf(); b.Add(Data.AsSpan(n.Off, n.End - n.Off)); int p = (int)(n.Lay & 0x3FF); uint lay = n.Lay;
            if (p != 0 && want.TryGetValue(n.Name, out var w))
            {
                b.SetVec(8 * p, w.Pos); int r = (int)(lay >> 10 & 0x3FF);
                if (w.Yaw is { } y)
                {
                    if (r == 0 && b.Length % 16 == 0 && (lay >> 20 & 0x3FF) == 0) { r = b.Length / 8; b.U16(0).U16(0).U16(0).U16(0x1E26).Zero(8); lay |= (uint)r << 10; b.Set32(12, lay); }
                    if (r != 0) b.Set16(8 * r + 2, y);
                }
            }
            blobs.Add(b);
        }
        var at = new Dictionary<int, int>(); int pos = newOff; for (int i = 0; i < nodes.Count; i++) { at[nodes[i].Off] = pos; pos += blobs[i].Length; }
        var o = new Buf(); for (int i = 0; i < nodes.Count; i++) { blobs[i].Set32(0, nodes[i].Next != 0 ? at[nodes[i].Next] : 0); blobs[i].Set32(4, nodes[i].Child != 0 ? at[nodes[i].Child] : 0); o.Add(blobs[i].Span); }
        // new names: behind the last one of the first row
        var known = nodes.Select(n => n.Name).ToHashSet(); var fresh = (places ?? []).Where(p => !known.Contains(p.Name)).ToList(); if (fresh.Count == 0 || nodes.Count == 0) return o.Pad(16).ToArray();
        o.Pad(16); int last = 0; for (int k = 0; nodes[last].Next != 0 && k < nodes.Count; k++) last = nodes.FindIndex(n => n.Off == nodes[last].Next); o.Set32(at[nodes[last].Off] - newOff, newOff + o.Length);
        for (int i = 0; i < fresh.Count; i++) { bool y = fresh[i].Yaw != null; int here = newOff + o.Length; o.I32(i + 1 < fresh.Count ? here + (y ? 48 : 32) : 0).I32(0).U32(fresh[i].Name).U32(y ? 2u | 4u << 10 : 2u).Vec(fresh[i].Pos).I32(0); if (y) o.U16(0).U16(fresh[i].Yaw!.Value).U16(0).U16(0x1E26).Zero(8); }
        return o.Pad(16).ToArray();
    }

    byte[] MovedObjects(int newOff)
    {
        var (off, size) = Chunk(1); var b = new Buf(); b.Add(Data.AsSpan(off, size)); int delta = newOff - off; var seen = new HashSet<int>();
        void Fix(int q) { while (seen.Add(q)) { foreach (int x in new[] { 8, 16 }) { int v = _r.I32(q + x); if (v != 0) b.Set32(q - off + x, v + delta); } if ((_r.U8(q) & 1) != 0) return; q += 24; } }
        int o = off; while (o + 0x64 <= off + size && _r.I32(o + 0x60) is var q and not 0) { b.Set32(o - off + 0x60, q + delta); Fix(q); o += 0x70; }
        if (o + 4 <= off + size && _r.I32(o) is var t and not 0) { b.Set32(o - off, t + delta); Fix(t); }
        return b.ToArray();
    }

    /// <summary>Route table: heads, an empty head, then the stops in the same order.</summary>
    public static byte[] PathBytes(IReadOnlyList<ColRoute> l, int at)
    {
        var w = new Buf(); int p = at + 16 * (l.Count + 1); foreach (var r in l) { w.U32(r.Name).I32(r.Kind).I32(r.Stops.Count).I32(p); p += 48 * r.Stops.Count; } w.I32(0).U32(0x80000000).Zero(8);
        foreach (var r in l) foreach (var s in r.Stops) w.U32(s.Flag).U32(s.Group).Vec(s.Pos).Vec(s.Look).U16(s.Act & 0xFFFF).U16(s.Move & 0xFFFF).U16(s.Time & 0xFFFF).U16(s.Turn & 0xFFFF).U32((uint)s.Tail).U32((uint)(s.Tail >> 32));
        return w.ToArray();
    }

    byte[] Routes(int newOff)
    {
        var (off, size) = Chunk(7); var at = new List<int>(); int o = off;
        while (o + 16 <= off + size && _r.U32(o) != 0) { int p = _r.I32(o + 12); if (p < off || p >= off + size) return new byte[16]; at.Add(p); o += 16; }
        if (at.Count == 0) return new byte[16]; var b = new Buf(); b.Add(Data.AsSpan(off, size)); for (int i = 0; i < at.Count; i++) b.Set32(16 * i + 12, at[i] + newOff - off); return b.ToArray();
    }
}
