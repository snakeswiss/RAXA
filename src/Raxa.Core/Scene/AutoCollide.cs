// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>What a name tells about a thing or a picture, in several languages.</summary>
public static class Words
{
    public enum Kind { None, Fence, Leaves, Water, Ladder, Skip }
    static readonly Dictionary<string, Kind> Known = Make(
        (Kind.Fence, "fence fences fencing chainlink chain wire wires wiremesh grate grates grating grille grill lattice cage net nets netting barbwire barbed rails railing railings handrail banister grillage grillages cloture barreau barreaux rambarde garde zaun gitter gelaender gelander reja valla rete ringhiera grade cerca kanaami fensu"),
        (Kind.Leaves, "leaf leaves foliage bush bushes grass plant plants fern ferns ivy hedge branch branches weed weeds herbe feuille feuilles feuillage buisson blatt blaetter blatter busch laub hoja hojas hierba foglia foglie erba folha kusa happa"),
        (Kind.Water, "water sea ocean river lake mer eau wasser meer agua acqua mare mizu umi"),
        (Kind.Ladder, "ladder ladders echelle echelles leiter leitern escalera scaletta escada hashigo"),
        (Kind.Skip, "cable cables rope ropes cord antenna antennas rotor rotors propeller smoke steam lightbeam godray corde cordes antenne helice seil kabel cuerda"));
    static Dictionary<string, Kind> Make(params (Kind k, string w)[] l) => l.SelectMany(x => x.w.Split(' ').Select(w => (w, x.k))).DistinctBy(x => x.w).ToDictionary();

    /// <summary>Words of a name: "oldFence_02.png" has old, fence and png.</summary>
    public static IEnumerable<string> Split(string n)
    {
        const string From = "ÀÁÂÃÄÅÇÈÉÊËÌÍÎÏÑÒÓÔÕÖÙÚÛÜÝàáâãäåçèéêëìíîïñòóôõöùúûüýÿ", To = "AAAAAACEEEEIIIINOOOOOUUUUYaaaaaaceeeeiiiinooooouuuuyy"; var s = new System.Text.StringBuilder(); bool low = false; foreach (char x in n)
        {
            if (x is >= '\u0300' and <= '\u036f') continue; int k = From.IndexOf(x); char q = k >= 0 ? To[k] : x; bool letter = char.IsLetter(q); if (s.Length > 0 && (!letter || char.IsUpper(q) && low)) { yield return s.ToString(); s.Clear(); } low = letter && char.IsLower(q); if (letter) s.Append(char.ToLowerInvariant(q));
        }
        if (s.Length > 0) yield return s.ToString();
    }
    public static Kind Of(string n) { foreach (var w in Split(n)) if (Known.TryGetValue(w, out var k)) return k; return Kind.None; }

    static readonly (string sound, string words)[] Steps = [("IRON_A", "metal iron steel grate grating metall eisen stahl acier fer hierro ferro tetsu"), ("WOOD_A", "wood wooden plank planks crate bois planche holz brett madera legno madeira ki"), ("GRAS_A", "grass lawn herbe pelouse gras rasen hierba erba grama kusa"), ("SOIL_A", "soil dirt mud sand earth ground terre boue sable erde sand tierra terra tsuchi"), ("SNOW_A", "snow neige schnee nieve neve yuki"), ("ROCK_A", "rock stone cobble pierre roche fels stein piedra roccia pedra iwa"), ("PIPE_A", "pipe pipes duct tuyau rohr tubo")];
    /// <summary>Name of the step sound that fits a picture, null when its name tells nothing.</summary>
    public static string? Step(string n) { foreach (var w in Split(n)) foreach (var (s, l) in Steps) if (l.Split(' ').Contains(w)) return s; return null; }
}

/// <summary>
/// Everything a bare model needs to be played on, in one go: floors, walls, fences that bullets pass, simple shapes for round and complex things, backs of thin walls,
/// invisible walls where the world ends, railings and ledges to hang from, wall corners, ladders, crawl spaces and water. A start: a person has to go over it.
/// </summary>
public static class AutoCollide
{
    public sealed class Result
    {
        public readonly List<(int Id, string Name, List<ColFace> Faces)> Models = []; public readonly List<ColFace> Thin = [], Barriers = [], Ground = []; public List<CatchObj> Catches = []; public List<ColCorner> Corners = [];
        public readonly List<LadderObj> Ladders = []; public readonly List<(uint Id, ColZone Z)> Zones = []; public int Fences, Backs, Simple, Skipped, Unseen; public readonly List<string> Notes = [];
        public int Faces => Models.Sum(m => m.Faces.Count) + Thin.Count + Barriers.Count + Ground.Count; public int Count(uint zone) => Zones.Count(z => z.Id == zone);
    }

    const uint Crawl = 0x7AFC08, Indoor = 0x2826F3;
    sealed record Bar(Box B, List<V3> P, bool Whole = false);

    public static Result Run(MapDoc d, double least = 250, CancellationToken stop = default)
    {
        var r = new Result(); var level = d.All<MeshObj>().Where(m => m.Role == Role.Level && m.Mesh.Count > 0 && m.Key == null).ToList(); var bars = new List<Bar>(); var seas = new List<(Box b, double area)>(); var rungs = new List<Box>();
        StageScript? sc = null; foreach (var n in d.Base?.Scripts ?? []) try { sc = new StageScript(d.Base!.Files[n]); if (!sc.G.ReadOnly) break; sc = null; } catch (Exception e) when (e is FormatException or IndexOutOfRangeException or ArgumentException) { sc = null; }
        var kind = new Dictionary<uint, Words.Kind>(); var step = new Dictionary<uint, int>(); foreach (var t in d.Textures.Values) { kind[t.Code] = Words.Of(t.Name); if (Words.Step(t.Name) is { } s && d.Sounds.IndexOf(Hash.Str24(s)) is >= 0 and < 15 and var i) step[t.Code] = i; }

        foreach (var m in level) { stop.ThrowIfCancellationRequested(); var f = Model(m, kind, step, least, bars, seas, rungs, r); r.Models.Add((m.Id, m.Name, f)); }
        Panels(bars, rungs, r); bool kill = sc != null && Water.CanKill(sc); Seas(seas, r, kill);

        // who gets where, then the backs of single sheets that somebody can stand behind
        var doc = Trial(d, r); var hold = Hold(doc); var f1 = new Finder(doc, stop, true); Backs(r, hold, f1); if (r.Backs > 0) { doc = Trial(d, r); hold = Hold(doc); f1 = new Finder(doc, stop, true); }
        Edges(d, doc, hold, f1, kill, r, stop); if (r.Barriers.Count > 0) { doc = Trial(d, r); hold = Hold(doc); f1 = new Finder(doc, stop, true); } stop.ThrowIfCancellationRequested();

        if (sc == null || sc.CanCatch) r.Catches = f1.Catches(3500, 1000, stop); else r.Notes.Add(Tr.T("This base stage has no railings and ledges: none were made.")); uint id = 0; var bare = r.Barriers.Count > 0 ? Trial(d, r, false) : doc; r.Corners = (bare == doc ? f1 : new Finder(bare, stop, true)).Corners([], () => id++, stop); var wet = r.Zones.Where(z => z.Id == Water.Id).Select(z => z.Z).ToList(); r.Corners.RemoveAll(c => wet.Exists(z => Math.Abs(c.Center.X - z.Center.X) < z.Half.X && Math.Abs(c.Center.Z - z.Center.Z) < z.Half.Z && c.Center.Y - c.Half.Y < z.Center.Y + z.Half.Y));
        if (sc == null || sc.CanLadder) Ladders(rungs, hold, r); else if (rungs.Count > 0) r.Notes.Add(Tr.T("This base stage has no ladders: none were made."));
        Spaces(doc, hold, f1, d.Fx.Haze != null, r, stop); if (f1.Reach.Count < 200) r.Notes.Add(Tr.T("There is hardly any floor to walk on. Is the map the right size? A soldier is 1.8 m tall."));
        if (r.Faces > Checks.FastFaces) Unseen(r, hold, f1, stop); if (r.Faces > Checks.FastFaces) r.Notes.Add(Tr.T("{0} collision faces: under {1} the game is fastest. Take the collision of small things away or use boxes.", r.Faces, Checks.FastFaces)); return r;
    }

    static MapDoc Trial(MapDoc d, Result r, bool walls = true) { var t = d.Freeze(); t.Items.RemoveAll(i => i is ColObj { From: > 0 } || i.Auto || i is ColObj { From: 0, Name: "Collision" }); foreach (var (_, _, f) in r.Models) if (f.Count > 0) t.Items.Add(new ColObj { Faces = f }); t.Items.Add(new ColObj { Faces = [.. r.Thin, .. r.Ground, .. walls ? r.Barriers : []] }); return t; }
    static Solid Hold(MapDoc t) => Solid.Of(t.All<ColObj>().Where(c => c.From >= 0).SelectMany(c => c.Faces), Surface.Holds);

    // ---------------------------------------------------------------- shapes
    static List<ColFace> Model(MeshObj m, Dictionary<uint, Words.Kind> kind, Dictionary<uint, int> step, double least, List<Bar> bars, List<(Box, double)> seas, List<Box> rungs, Result r)
    {
        var w = m.World(); var own = Words.Of(m.Name); if (own is Words.Kind.Leaves or Words.Kind.Skip) { r.Skipped++; return []; } var piece = w.Pieces(out int np, 2); var tris = new List<int>[np]; for (int i = 0; i < np; i++) tris[i] = []; for (int t = 0; t < w.Count; t++) tris[piece[t]].Add(t); uint slot = (uint)Math.Clamp(m.Sound, 0, 15) << 28;
        V3 P(int t, int k) => V3.From(w.P[3 * t + k]); Words.Kind Of(int t) => own != Words.Kind.None ? own : kind.GetValueOrDefault(w.Tex[t]); var plain = new List<ColFace>(); var body = new List<int>();
        static (int, int, int) Mid(Soup s, int t) { var c = (s.P[3 * t] + s.P[3 * t + 1] + s.P[3 * t + 2]) / 30; return ((int)MathF.Round(c.X), (int)MathF.Round(c.Y), (int)MathF.Round(c.Z)); } var twin = Enumerable.Range(0, w.Count).CountBy(t => Mid(w, t)).ToDictionary();
        void Put(int t, List<ColFace> to)
        {
            var v = new[] { P(t, 0).Round, P(t, 1).Round, P(t, 2).Round }; var n = V3.Newell(v); if (n.Length < 100) return; bool steep = Math.Abs(n.Unit.Y) < .5, fence = steep && m.ColMat == Surface.Auto && ((w.Mode[t] & Draw.Cutout) != 0 || Of(t) == Words.Kind.Fence); uint mat = fence ? Surface.Fence : Surface.For(m.ColMat, n.Unit); uint s = n.Unit.Y > .5 && m.Sound == 0 && step.TryGetValue(w.Tex[t], out int q) ? (uint)q << 28 : slot;
            to.Add(new ColFace { V = v, Mat = mat & 0x0FFFFFFF | s }); if (fence) { r.Fences++; if ((w.Mode[t] & Draw.OneSide) == 0 && twin[Mid(w, t)] == 1) to.Add(new ColFace { V = [v[0], v[2], v[1]], Mat = mat & 0x0FFFFFFF | s }); }
        }
        if (m.Collide == ColMode.Box) return ColMake.From(m, least);
        foreach (var l in tris)
        {
            l.RemoveAll(t => (w.Mode[t] & (Draw.Late | Draw.Decal)) != 0 || Of(t) is Words.Kind.Leaves or Words.Kind.Skip); if (l.Count == 0) continue;
            foreach (var t in l.Where(t => Of(t) == Words.Kind.Water).ToList()) { var n = V3.From(w.FaceNormal(t)); if (Math.Abs(n.Unit.Y) < .7) continue; var b = Box.Empty; for (int k = 0; k < 3; k++) b.Add(P(t, k)); seas.Add((b, n.Length / 2)); l.Remove(t); } if (l.Count == 0) continue;
            var box = Box.Empty; foreach (int t in l) for (int k = 0; k < 3; k++) box.Add(P(t, k)); var z = box.Size; if (l.All(t => Of(t) == Words.Kind.Ladder)) { rungs.Add(box); continue; } if (z.MaxPart < least) { r.Skipped++; continue; }
            var pts = l.SelectMany(t => new[] { P(t, 0), P(t, 1), P(t, 2) }).Distinct().ToList(); var (a, c, turn) = Turned(pts); var dim = new[] { a, c, z.Y }.Order().ToArray(); if (dim[1] < 130) { bars.Add(new(box, pts)); continue; }
            if (c < 200 && a > 600 && z.Y is > 500 and < 3000) { var side = new V3(Math.Cos(turn), 0, -Math.Sin(turn)); double front = l.Sum(t => { var n = V3.From(w.FaceNormal(t)); return Math.Max(0, n.Dot(side)) / 2; }); if (front < .45 * a * z.Y) { bars.Add(new(box, pts, true)); continue; } }
            if (c < 200 && a is > 250 and < 950 && z.Y > 2000 && l.Count >= 40) { rungs.Add(box); continue; }
            if (l.Count >= 24 && z.MaxPart < 12000 && !l.Exists(t => Of(t) == Words.Kind.Fence || (w.Mode[t] & Draw.Cutout) != 0) && Prism(w, l, pts) is { } p) { r.Simple++; foreach (var v in p) plain.Add(new ColFace { V = v, Mat = Surface.For(m.ColMat, V3.Newell(v).Unit) & 0x0FFFFFFF | slot }); continue; }
            body.AddRange(l);
        }
        var rest = new List<ColFace>(); foreach (int t in body) Put(t, rest); var faces = FaceMerge.Run(rest);
        // a car, a machine: some stacked shapes instead of hundreds of faces
        var all = m.Bounds().Size; if (faces.Count > 90 && all.MaxPart < 12000 && all.Y < 6000) { var s = Stack(w, body); if (s.Count < faces.Count / 2) { r.Simple++; faces = s.ConvertAll(v => new ColFace { V = v, Mat = Surface.For(m.ColMat, V3.Newell(v).Unit) & 0x0FFFFFFF | slot }); } }
        return [.. faces, .. plain];
    }

    /// <summary>Length, width and direction of the smallest upright box round some points.</summary>
    static (double a, double b, double turn) Turned(List<V3> p)
    {
        var h = Hull(p); double best = double.MaxValue; (double, double, double) o = (0, 0, 0); if (h.Count < 2) return o; for (int i = 0; i < h.Count; i++)
        {
            var e = h[(i + 1) % h.Count] - h[i]; if (e.Length < 1) continue; var u = e.Unit; var v = new V3(-u.Z, 0, u.X); double a = h.Max(q => q.Dot(u)) - h.Min(q => q.Dot(u)), b = h.Max(q => q.Dot(v)) - h.Min(q => q.Dot(v)); if (a * b < best - 1e-6) { best = a * b; o = a >= b ? (a, b, Math.Atan2(u.X, u.Z)) : (b, a, Math.Atan2(v.X, v.Z)); }
        }
        return o;
    }

    /// <summary>Outline from above, each next corner to the left.</summary>
    static List<V3> Hull(IEnumerable<V3> pts)
    {
        var p = pts.Select(q => new V3(q.X, 0, q.Z)).Distinct().OrderBy(q => q.X).ThenBy(q => q.Z).ToList(); if (p.Count < 3) return p; static double Side(V3 o, V3 a, V3 b) => (a.X - o.X) * (b.Z - o.Z) - (a.Z - o.Z) * (b.X - o.X);
        List<V3> Half(IEnumerable<V3> s) { var l = new List<V3>(); foreach (var q in s) { while (l.Count > 1 && Side(l[^2], l[^1], q) <= 1e-6) l.RemoveAt(l.Count - 1); l.Add(q); } l.RemoveAt(l.Count - 1); return l; } var a = Half(p); p.Reverse(); a.AddRange(Half(p)); return a;
    }
    static double Area(List<V3> h) { double s = 0; for (int i = 0; i < h.Count; i++) { var a = h[i]; var b = h[(i + 1) % h.Count]; s += a.X * b.Z - b.X * a.Z; } return Math.Abs(s) / 2; }
    /// <summary>Fewer corners for nearly the same outline.</summary>
    static List<V3> Plain(List<V3> h, int most = 8)
    {
        h = [.. h]; double all = Area(h); while (h.Count > 4) { int at = -1; double low = double.MaxValue; for (int i = 0; i < h.Count; i++) { double a = Area([h[(i + h.Count - 1) % h.Count], h[i], h[(i + 1) % h.Count]]); if (a < low) { low = a; at = i; } } if (h.Count <= most && low > all * .01) break; h.RemoveAt(at); } return h;
    }

    /// <summary>Sides, top and bottom over an outline.</summary>
    static List<V3[]> Block(List<V3> h, double lo, double hi, bool bottom = true)
    {
        var o = new List<V3[]>(); V3 L(V3 p) => new V3(p.X, lo, p.Z).Round; V3 H(V3 p) => new V3(p.X, hi, p.Z).Round; for (int i = 0; i < h.Count; i++) { var a = h[i]; var b = h[(i + 1) % h.Count]; if ((b - a).Length >= 20) o.Add([L(a), H(a), H(b), L(b)]); }
        for (int i = 1; i + 1 < h.Count; i += 2) { bool four = i + 2 < h.Count; o.Add(four ? [H(h[0]), H(h[i + 2]), H(h[i + 1]), H(h[i])] : [H(h[0]), H(h[i + 1]), H(h[i])]); if (bottom) o.Add(four ? [L(h[0]), L(h[i]), L(h[i + 1]), L(h[i + 2])] : [L(h[0]), L(h[i]), L(h[i + 1])]); } return o;
    }

    /// <summary>A barrel, a post or a crate with trimmings becomes a block with up to eight sides, when nearly all of it lies on such a block.</summary>
    static List<V3[]>? Prism(Soup w, List<int> tris, List<V3> pts)
    {
        var h = Plain(Hull(pts)); if (h.Count < 3 || Area(h) < 10000) return null; double lo = pts.Min(p => p.Y), hi = pts.Max(p => p.Y), tol = Math.Max(90, Math.Min(Math.Sqrt(Area(h)), hi - lo) * .09), on = 0, all = 0, top = 0;
        foreach (int t in tris)
        {
            var c = V3.From((w.P[3 * t] + w.P[3 * t + 1] + w.P[3 * t + 2]) / 3); var n = V3.From(w.FaceNormal(t)); double a = n.Length / 2; if (a < 1) continue; all += a; double deep = double.MaxValue; for (int i = 0; i < h.Count; i++) { var e = (h[(i + 1) % h.Count] - h[i]).Unit; deep = Math.Min(deep, (c.X - h[i].X) * -e.Z + (c.Z - h[i].Z) * e.X); }
            bool flat = Math.Abs(n.Unit.Y) > .6; if (deep < tol && !flat || flat && (hi - c.Y < tol || c.Y - lo < tol)) on += a; if (n.Unit.Y > .6 && hi - c.Y < tol) top += a;
        }
        return on > .78 * all && top > .45 * Area(h) ? Block(h, lo, hi) : null;
    }

    /// <summary>Up to three layers, each with its own outline, cut where they fit best.</summary>
    static List<V3[]> Stack(Soup w, List<int> tris)
    {
        double lo = double.MaxValue, hi = double.MinValue; foreach (int t in tris) for (int k = 0; k < 3; k++) { lo = Math.Min(lo, w.P[3 * t + k].Y); hi = Math.Max(hi, w.P[3 * t + k].Y); } const int N = 12; var at = Enumerable.Range(0, N + 1).Select(i => lo + (hi - lo) * i / N).ToArray();
        // points of every thin layer: corners inside and edges cut at its borders
        var slab = new List<V3>[N]; for (int i = 0; i < N; i++) slab[i] = []; foreach (int t in tris) for (int k = 0; k < 3; k++) { var a = V3.From(w.P[3 * t + k]); var b = V3.From(w.P[3 * t + (k + 1) % 3]); for (int i = 0; i < N; i++) { if (a.Y >= at[i] - .5 && a.Y <= at[i + 1] + .5) slab[i].Add(a); foreach (double y in new[] { at[i], at[i + 1] }) if (a.Y < y != b.Y < y) slab[i].Add(a + (b - a) * ((y - a.Y) / (b.Y - a.Y))); } }
        for (int i = 0; i < N; i++) slab[i] = Hull(slab[i]); var cost = new double[N, N + 1]; var hull = new List<V3>[N, N + 1]; for (int i = 0; i < N; i++) { var p = new List<V3>(); for (int j = i + 1; j <= N; j++) { p.AddRange(slab[j - 1]); p = Hull(p); hull[i, j] = p; cost[i, j] = Area(p) * (at[j] - at[i]); } }
        (int a, int b) cut = (0, 0); double best = cost[0, N]; for (int a = 1; a < N; a++) { double c2 = (cost[0, a] + cost[a, N]) * 1.06; if (c2 < best) { best = c2; cut = (a, a); } for (int b = a + 1; b < N; b++) { double c3 = (cost[0, a] + cost[a, b] + cost[b, N]) * 1.12; if (c3 < best) { best = c3; cut = (a, b); } } }
        var o = new List<V3[]>(); void Put(int i, int j) { if (j > i && hull[i, j].Count >= 3) o.AddRange(Block(Plain(hull[i, j], 6), at[i], at[j])); } Put(0, cut.a == 0 ? N : cut.a); if (cut.a > 0) { Put(cut.a, cut.b); Put(cut.b, N); } return o;
    }

    /// <summary>Thin bars that stand together are a railing or a fence; what hangs alone is a cable.</summary>
    static void Panels(List<Bar> bars, List<Box> rungs, Result r)
    {
        int n = bars.Count; var root = Enumerable.Range(0, n).ToArray(); int Find(int x) { while (root[x] != x) x = root[x] = root[root[x]]; return x; } var by = Enumerable.Range(0, n).OrderBy(i => bars[i].B.Lo.X).ToArray();
        for (int i = 0; i < n; i++) for (int j = i + 1; j < n && bars[by[j]].B.Lo.X <= bars[by[i]].B.Hi.X + 60; j++) { var a = bars[by[i]].B; var b = bars[by[j]].B; if (a.Lo.Y - 60 < b.Hi.Y && b.Lo.Y - 60 < a.Hi.Y && a.Lo.Z - 60 < b.Hi.Z && b.Lo.Z - 60 < a.Hi.Z) root[Find(by[i])] = Find(by[j]); }
        foreach (var g in Enumerable.Range(0, n).GroupBy(Find))
        {
            // two posts and rungs at even steps
            if (Rungs([.. g.Select(i => bars[i].B)]) is { } ladder) { rungs.Add(ladder); continue; }
            var p = g.SelectMany(i => bars[i].P).ToList(); var (a, b, turn) = Turned(p); double lo = p.Min(q => q.Y), hi = p.Max(q => q.Y), h = hi - lo; if (h < 500 || a < 500 && g.Count() < 2) { r.Skipped++; continue; }
            double long0 = g.Sum(i => bars[i].B.Size.Length); if (b < 450 && a > 600) { if (!g.Any(i => bars[i].Whole) && (long0 * 120 < .12 * a * h || g.Count() < 2 && h > a)) { r.Skipped++; continue; } var u = new V3(Math.Sin(turn), 0, Math.Cos(turn)); var v = new V3(u.Z, 0, -u.X); double m = (p.Max(q => q.Dot(v)) + p.Min(q => q.Dot(v))) / 2, s = p.Min(q => q.Dot(u)), e = p.Max(q => q.Dot(u)); var A = u * s + v * m; var B = u * e + v * m; V3[] f = [(A + new V3(0, lo, 0)).Round, (A + new V3(0, hi, 0)).Round, (B + new V3(0, hi, 0)).Round, (B + new V3(0, lo, 0)).Round]; r.Thin.Add(new ColFace { V = f, Mat = Surface.Fence }); r.Thin.Add(new ColFace { V = [.. f.Reverse()], Mat = Surface.Fence }); r.Fences += 2; }
            else if (a < 3000 && g.Count() > 3) { foreach (var f in Block(Plain(Hull(p), 6), lo, hi)) r.Thin.Add(new ColFace { V = f, Mat = Math.Abs(V3.Newell(f).Unit.Y) > .5 ? Surface.For(Surface.Auto, V3.Newell(f).Unit) : Surface.Fence }); r.Fences++; } else r.Skipped++;
        }
    }

    static Box? Rungs(List<Box> l)
    {
        var all = Box.Empty; foreach (var b in l) { all.Add(b.Lo); all.Add(b.Hi); } var z = all.Size; double w = Math.Max(z.X, z.Z); if (z.Y < 1800 || w is < 250 or > 950 || Math.Min(z.X, z.Z) > 300) return null; var cross = l.Where(b => b.Size.Y < 130 && Math.Max(b.Size.X, b.Size.Z) > .6 * w).Select(b => b.Center.Y).Order().ToList(); if (cross.Count < 4 || l.Count(b => b.Size.Y > .6 * z.Y) < 2) return null;
        var gap = cross.Zip(cross.Skip(1), (x, y) => y - x).Where(x => x > 60).Order().ToList(); return gap.Count >= 3 && gap[^1] < 600 && gap[gap.Count / 2] is > 150 and < 550 ? all : null;
    }

    // ---------------------------------------------------------------- water and borders
    static void Seas(List<(Box b, double area)> seas, Result r, bool kill)
    {
        foreach (var g in seas.GroupBy(s => Math.Round(s.b.Hi.Y / 250)))
        {
            if (g.Sum(s => s.area) < 4e6) continue; var b = Box.Empty; foreach (var s in g) { b.Add(s.b.Lo); b.Add(s.b.Hi); } double y = g.Max(s => s.b.Hi.Y), deep = kill ? 4000 : 700; var half = new V3(b.Size.X / 2, deep / 2, b.Size.Z / 2); r.Zones.Add((Water.Id, new ColZone { Id = Water.Id, Center = new(b.Center.X, y - deep / 2, b.Center.Z), Half = half }));
            if (kill) r.Zones.Add((Water.KillId, new ColZone { Id = Water.KillId, Center = new(b.Center.X, y - 1000 - 1500, b.Center.Z), Half = half with { Y = 1500 } })); else { double f = y - 600; int nx = (int)Math.Ceiling(b.Size.X / 20000), nz = (int)Math.Ceiling(b.Size.Z / 20000); for (int i = 0; i < nx; i++) for (int j = 0; j < nz; j++) { double x0 = b.Lo.X + b.Size.X * i / nx, x1 = b.Lo.X + b.Size.X * (i + 1) / nx, z0 = b.Lo.Z + b.Size.Z * j / nz, z1 = b.Lo.Z + b.Size.Z * (j + 1) / nz; r.Ground.Add(new ColFace { V = [new V3(x0, f, z0).Round, new V3(x0, f, z1).Round, new V3(x1, f, z1).Round, new V3(x1, f, z0).Round], Mat = Surface.Floor }); } }
        }
        if (r.Zones.Count > 0) r.Notes.Add(kill ? Tr.T("Water found: who falls in dies.") : Tr.T("Water found: it is 0.6 m deep to stand in. For deadly water take RAVINE (n13kai) as the base."));
    }

    /// <summary>A wall of one sheet stops from its front only.</summary>
    static void Backs(Result r, Solid hold, Finder f)
    {
        var col = new List<(float y, int tri)>(); foreach (var (_, _, l) in r.Models)
        {
            foreach (var c in l.ToList())
            {
                if (!Surface.Holds(c.Mat) || (c.Mat & 0xFFFFFF) == Surface.Fence) continue; var n = V3.Newell(c.V); if (n.Length < 20000 || Math.Abs(n.Unit.Y) > .5) continue; var u = n.Unit.F; var mid = (c.V.Aggregate(V3.Zero, (a, b) => a + b) / c.V.Length).F; bool open = true, behind = false;
                foreach (var p in c.V.Select(v => Vector3.Lerp(mid, v.F, .6f)).Append(mid)) { if (hold.Cast(p - u * 4, -u, 2500, out _, out int t) && Vector3.Dot(hold.N[t], u) < -.05f) { open = false; break; } hold.Column(p.X - u.X * 420, p.Z - u.Z * 420, col); foreach (var (y, t2) in col) if (hold.N[t2].Y > .5f && y < p.Y + 100) { behind |= p.Y - y < 1800 && f.Near(new(p.X - u.X * 420, y, p.Z - u.Z * 420), 400); break; } }
                if (open && behind) { l.Add(new ColFace { V = [.. c.V.Reverse()], Mat = c.Mat }); r.Backs++; }
            }
        }
    }

    /// <summary>Where a player would walk off the world: a wall that only bodies feel, or a deadly fall when the base stage knows it.</summary>
    static void Edges(MapDoc d, MapDoc doc, Solid hold, Finder f, bool kill, Result r, CancellationToken stop)
    {
        var col = new List<(float y, int tri)>(); const float st = 200; var walls = new List<(Vector3 a, Vector3 b, Vector3 o)>(); int n0 = 0; foreach (var c in doc.All<ColObj>().Where(c => c.From >= 0).SelectMany(c => c.Faces))
        {
            if ((++n0 & 255) == 0) stop.ThrowIfCancellationRequested(); if (!Surface.Holds(c.Mat) || V3.Newell(c.V).Unit.Y < .7) continue; var mid = (c.V.Aggregate(V3.Zero, (a, b) => a + b) / c.V.Length).F;
            for (int i = 0; i < c.V.Length; i++)
            {
                var a = c.V[i].F; var b = c.V[(i + 1) % c.V.Length].F; var e = b - a; float len = e.Length(); if (len < 100) continue; e /= len; var o = Vector3.Normalize(new Vector3(-e.Z, 0, e.X)); if (Vector3.Dot(o, mid - a) > 0) o = -o; int k = Math.Max(1, (int)(len / st)); int from = -1;
                bool Void(Vector3 p)
                {
                    if (!f.Near(p - o * 300, 420)) return false; hold.Column(p.X + o.X * 120, p.Z + o.Z * 120, col); foreach (var (y, t) in col) if (hold.N[t].Y > .35f && MathF.Abs(y - p.Y) < 500) return false; if (hold.Blocked(p - o * 250 + Vector3.UnitY * 900, p + o * 450 + Vector3.UnitY * 900) || hold.Blocked(p - o * 250 + Vector3.UnitY * 400, p + o * 450 + Vector3.UnitY * 400)) return false;
                    foreach (float far in new[] { 400f, 900f }) { hold.Column(p.X + o.X * far, p.Z + o.Z * far, col); foreach (var (y, t) in col) if (MathF.Abs(hold.N[t].Y) > .35f && y < p.Y + 100) return false; } return true;
                }
                for (int j = 0; j <= k; j++) { bool v = j < k && Void(a + e * (len * (j + .5f) / k)); if (v && from < 0) from = j; if (!v && from >= 0) { walls.Add((a + e * (len * from / k), a + e * (len * j / k), o)); from = -1; } }
            }
        }
        if (walls.Count == 0) return; if (kill) { var b = doc.All<ColObj>().Where(c => c.Faces.Count > 0).Select(c => c.Bounds()).Aggregate((x, y) => { x.Add(y); return x; }); r.Zones.Add((Water.KillId, new ColZone { Id = Water.KillId, Center = new(b.Center.X, b.Lo.Y - 6000, b.Center.Z), Half = new(b.Size.X / 2 + 20000, 2000, b.Size.Z / 2 + 20000) })); return; }
        foreach (var (a, b, o) in walls) { var e = Vector3.Normalize(b - a) * 60; V3 P(Vector3 p, float y) => new V3(p.X, p.Y + y, p.Z).Round; var A = a - e; var B = b + e; var v = new[] { P(A, -300), P(A, 3500), P(B, 3500), P(B, -300) }; if (V3.Newell(v).Dot(V3.From(o)) > 0) Array.Reverse(v); r.Barriers.Add(new ColFace { V = v, Mat = Surface.BodyOnly }); }
        var merged = FaceMerge.Run(r.Barriers); r.Barriers.Clear(); r.Barriers.AddRange(merged);
    }

    /// <summary>Takes away faces that nobody can touch and that no place with a player on it can see: no bullet gets there either.</summary>
    static void Unseen(Result r, Solid hold, Finder f, CancellationToken stop)
    {
        if (f.Reach.Count < 200) return; var eyes = f.Reach.Where((_, i) => i % Math.Max(1, f.Reach.Count / 1500) == 0).Select(p => p + Vector3.UnitY * 1500).ToArray(); var lost = new System.Collections.Concurrent.ConcurrentBag<ColFace>();
        Parallel.ForEach(r.Models.SelectMany(m => m.Faces), new ParallelOptions { CancellationToken = stop }, c =>
        {
            var n = V3.Newell(c.V).Unit.F; var mid = (c.V.Aggregate(V3.Zero, (a, b) => a + b) / c.V.Length).F; var pts = new List<Vector3> { mid }; for (int i = 0; i < c.V.Length; i++) { var a = c.V[i].F; var b = c.V[(i + 1) % c.V.Length].F; pts.Add(Vector3.Lerp(mid, a, .9f)); int k = Math.Clamp((int)(Vector3.Distance(a, b) / 1500), 1, 8); for (int j = 0; j < k; j++) pts.Add(Vector3.Lerp(mid, Vector3.Lerp(a, b, (j + .5f) / k), .85f)); }
            foreach (var p in pts) { var q = p + n * 250; for (float y = 200; y > -2100; y -= 450) if (f.Near(q with { Y = q.Y + y }, 500)) return; }
            var near = eyes.Where(e => Vector3.Dot(e - mid, n) > 0).OrderBy(e => Vector3.DistanceSquared(e, mid)).ToArray(); int step = Math.Max(1, near.Length / 60); foreach (var p in pts) { var q = p + n * 8; for (int i = 0; i < near.Length; i += i < 24 ? 1 : step) if (!hold.Blocked(q, near[i])) return; } lost.Add(c);
        });
        var gone = lost.ToHashSet(); foreach (var (_, _, l) in r.Models) r.Unseen += l.RemoveAll(gone.Contains);
    }

    // ---------------------------------------------------------------- ladders and low places
    static void Ladders(List<Box> rungs, Solid hold, Result r)
    {
        // pieces of one ladder belong together
        var l = new List<Box>(); foreach (var b in rungs.OrderBy(b => b.Lo.Y)) { int i = l.FindIndex(q => q.Lo.X - 150 < b.Hi.X && b.Lo.X - 150 < q.Hi.X && q.Lo.Z - 150 < b.Hi.Z && b.Lo.Z - 150 < q.Hi.Z && b.Lo.Y < q.Hi.Y + 700); if (i < 0) l.Add(b); else { var q = l[i]; q.Add(b); l[i] = q; } } int bad = 0; var col = new List<(float y, int tri)>();
        foreach (var b in l)
        {
            if (b.Size.Y < 1500 || Math.Min(b.Size.X, b.Size.Z) > 900) continue; var c = b.Center; double foot = double.NaN, top = double.NaN; V3 into = default; foreach (var way in new[] { new V3(1, 0, 0), new V3(-1, 0, 0), new V3(0, 0, 1), new V3(0, 0, -1) })
            {
                // the climber looks at the wall behind the rungs, in front of them is room
                if (!hold.Cast(c.F, way.F, 900, out _, out _) || hold.Cast(c.F, -way.F, 700, out _, out _)) continue; var s = c - way * 600; hold.Column((float)s.X, (float)s.Z, col); foreach (var (y, t) in col) if (hold.N[t].Y > .5f && y < b.Lo.Y + 500) { foot = y; break; } s = c + way * 600; hold.Column((float)s.X, (float)s.Z, col); foreach (var (y, t) in col) if (hold.N[t].Y > .5f && y > b.Lo.Y + 2000 && y < b.Hi.Y + 400) { top = y; break; } into = way; if (!double.IsNaN(foot) && !double.IsNaN(top)) break;
            }
            int h = double.IsNaN(foot) || double.IsNaN(top) ? 0 : (int)Math.Round((top - foot) / 500) * 500; if (h < 3000 || Math.Abs(top - foot - h) > 80) { bad++; continue; } if (r.Ladders.Count >= StageScript.MaxLadders) break; hold.Cast(c.F, into.F, 900, out float wall, out _); var at = c + into * wall; r.Ladders.Add(new LadderObj { Base = new V3(at.X, foot, at.Z).Round, Height = h, Turn16 = (int)Math.Round(Item.Wrap(Math.Atan2(into.X, into.Z) * 180 / Math.PI) / 90) * 16384 & 0xFFFF });
        }
        if (bad > 0) r.Notes.Add(Tr.T("{0} ladders do not fit: the game needs a floor at both ends and a height of 3, 3.5, 4 ... m.", bad));
    }

    /// <summary>Places that are too low to stand in get the crawl space of the game, rooms with a roof the indoor zone when the map has dust.</summary>
    static void Spaces(MapDoc doc, Solid hold, Finder f, bool dust, Result r, CancellationToken stop)
    {
        const float S = 250; var col = new List<(float y, int tri)>(); var low = new Dictionary<(int x, int z), List<float>>(); float? At(int x, int z, float near)
        {
            if (!low.TryGetValue((x, z), out var l))
            {
                low[(x, z)] = l = []; hold.Column(x * S + 1.3f, z * S + .7f, col); for (int i = 0; i < col.Count; i++) { if (hold.N[col[i].tri].Y < .8f) continue; float head = float.MaxValue; for (int k = i - 1; k >= 0; k--) if (col[k].y - col[i].y > 60) { head = col[k].y - col[i].y; break; } if (head is > 420 and < 1120) l.Add(col[i].y); }
            }
            foreach (var y in l) if (MathF.Abs(y - near) <= 300) return y; return null;
        }
        var cells = new Dictionary<(int x, int z), float>(); var q = new Queue<(int x, int z, float y)>(); int n0 = 0; void Next(int x, int z, float y) { for (int k = 0; k < 4; k++) { int a = x + (k == 0 ? 1 : k == 1 ? -1 : 0), b = z + (k == 2 ? 1 : k == 3 ? -1 : 0); if (cells.ContainsKey((a, b)) || At(a, b, y) is not { } h) continue; var up = Vector3.UnitY * 210; if (hold.Blocked(new Vector3(x * S + 1.3f, MathF.Max(y, h), z * S + .7f) + up, new Vector3(a * S + 1.3f, MathF.Max(y, h), b * S + .7f) + up, 1)) continue; cells[(a, b)] = h; q.Enqueue((a, b, h)); } }
        foreach (var p in f.Reach) { if ((++n0 & 1023) == 0) stop.ThrowIfCancellationRequested(); Next((int)MathF.Round((p.X - 1.3f) / S), (int)MathF.Round((p.Z - .7f) / S), p.Y); } while (q.TryDequeue(out var c)) Next(c.x, c.z, c.y);
        foreach (var (b, y) in Rectangles(cells, 150).Where(x => Math.Max(x.b.Size.X, x.b.Size.Z) >= 1000 && Math.Min(x.b.Size.X, x.b.Size.Z) >= 500).OrderByDescending(x => x.b.Size.X * x.b.Size.Z).Take(40)) r.Zones.Add((Crawl, new ColZone { Id = Crawl, Center = new(b.Center.X, y + 250, b.Center.Z), Half = new(b.Size.X / 2, 250, b.Size.Z / 2) }));
        if (!dust) return; var roof = new Dictionary<(int, int), float>(); foreach (var p in f.Reach) if (hold.Cast(p + Vector3.UnitY * 1500, Vector3.UnitY, 9000, out _, out _)) roof.TryAdd(((int)MathF.Round((p.X - 1.3f) / S), (int)MathF.Round((p.Z - .7f) / S)), p.Y);
        foreach (var (b, y) in Rectangles(roof, 400).Where(x => Math.Min(x.b.Size.X, x.b.Size.Z) >= 2500).OrderByDescending(x => x.b.Size.X * x.b.Size.Z).Take(20)) r.Zones.Add((Indoor, new ColZone { Id = Indoor, Center = new(b.Center.X, y + 1500, b.Center.Z), Half = new(b.Size.X / 2, 1700, b.Size.Z / 2) }));
    }

    /// <summary>Covers cells with few boxes, the largest first.</summary>
    static List<(Box b, double y)> Rectangles(Dictionary<(int x, int z), float> cells, float flat)
    {
        const double S = 250; var o = new List<(Box, double)>(); var left = new Dictionary<(int x, int z), float>(cells); while (left.Count > 3 && o.Count < 200)
        {
            (int a, int b, int c, int d, int n) best = (0, 0, 0, 0, 0); double at = 0; var rows = left.Keys.GroupBy(k => k.z).ToDictionary(g => g.Key, g => g.Select(k => k.x).ToHashSet());
            foreach (var (x, z) in left.Keys) { if (left.ContainsKey((x - 1, z)) && left.ContainsKey((x, z - 1)) && left.ContainsKey((x - 1, z - 1))) continue; float y = left[(x, z)]; int wide = int.MaxValue; for (int j = 0; ; j++) { int w = 0; while (w < wide && left.TryGetValue((x + w, z + j), out var h) && MathF.Abs(h - y) <= flat) w++; if (w == 0) break; wide = w; if (wide * (j + 1) > best.n) { best = (x, z, x + wide - 1, z + j, wide * (j + 1)); at = y; } } }
            if (best.n < 4) break; for (int x = best.a; x <= best.c; x++) for (int z = best.b; z <= best.d; z++) left.Remove((x, z)); var b = Box.Empty; b.Add(new V3((best.a - .5) * S, at, (best.b - .5) * S)); b.Add(new V3((best.c + .5) * S, at, (best.d + .5) * S)); o.Add((b, at));
        }
        return o;
    }

    // ---------------------------------------------------------------- onto the map
    /// <summary>Takes away what the last run made and puts the new result in. Call inside a change. Things made by hand stay.</summary>
    public static void Put(MapDoc d, Result r, Func<string, string> title)
    {
        foreach (var i in d.Items.Where(i => i.Auto || i is ColObj { From: > 0 } || i is ColObj { From: 0, Name: "Collision" }).ToList()) d.Remove(i.Id); foreach (var (id, name, f) in r.Models) { if (d.Own<MeshObj>(id) is not { } m) continue; if (m.Collide == ColMode.None) m.Collide = ColMode.Faces; if (f.Count > 0) d.Add(new ColObj { Name = name, From = id, Faces = f }); }
        void Set(List<ColFace> f, string n) { if (f.Count > 0) d.Add(new ColObj { Name = title(n), Faces = f, Auto = true }); } Set(r.Thin, "Thin railings and fences"); Set(r.Ground, "Ground under water"); Set(r.Barriers, "Invisible walls");
        bool Close(V3 a, V3 b, double by) => (a - b).Length < by; var hand = d.All<CatchObj>().ToList(); int n = hand.Count; foreach (var c in r.Catches) { if (hand.Exists(o => o.Out.Dot(c.Out) > .97 && Math.Abs(o.A.Y - c.A.Y) < 300 && Math.Abs((c.Position - o.A).Dot(o.Out)) < 300 && (o.Position - c.Position).Length < (o.Length + c.Length) / 2 - 100)) continue; c.Zone = d.FreeId(0x86C700); c.Line = d.FreeId(0x28E100); c.Name = $"{title(c.Kind == CatchKind.Railing ? "Railing" : "Ledge")} {++n}"; c.Auto = true; d.Add(c); }
        var old = d.All<CornerObj>().ToList(); uint free = d.FreeId(0x13000); n = old.Count; foreach (var c in r.Corners) { if (old.Exists(o => Close(o.C.Center, c.Center, 400))) continue; c.Id = free = d.FreeId(free); free++; d.Add(new CornerObj { C = c, Name = title("Corner") + " " + ++n, Auto = true }); }
        foreach (var l in r.Ladders) { if (d.All<LadderObj>().Any(o => Close(o.Base, l.Base, 600)) || d.All<LadderObj>().Count() >= StageScript.MaxLadders) continue; l.Name = Tr.T("Ladder {0}", d.All<LadderObj>().Count() + 1); l.OnMap = d.All<LadderObj>().Count(q => q.OnMap) < StageScript.MaxMarks; l.Auto = true; LadderObj.NewIds(d, l); d.Add(l); }
        foreach (var g in r.Zones.GroupBy(z => z.Id)) { int k = 0; var mine = d.All<ZoneObj>().Where(z => (z.Z.Id & 0xFFFFFF) == g.Key).ToList(); foreach (var (_, z) in g) if (!mine.Exists(o => Close(o.Z.Center, z.Center, 500))) d.Add(new ZoneObj { Name = title(ZoneKind.Key(g.Key)!) + " " + ++k, Z = z, Auto = true }); }
    }
}
