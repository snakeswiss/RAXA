// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>Storeys of the mini map: key B, 1, 2 or 3 and the height where it begins.</summary>
public sealed record MapPlan { public List<Storey> Storeys { get; init; } = []; public sealed record Storey(char Key, int From); }

/// <summary>Draws the mini map from the collision, in the look of the stock ones, and puts it into the files the stage already uses for it.</summary>
public sealed class MiniMap
{
    const float Chest = 900, Hips = 1000; const byte LineInk = 35, BlockInk = 93; static readonly Dictionary<char, uint> Element = new() { ['B'] = 0xC71, ['1'] = 0x686, ['2'] = 0x6A6, ['3'] = 0x6C6 };
    public int W, H; public double Scale; public int[] B = new int[8]; public readonly Dictionary<char, byte[]> Pics = []; public readonly List<MapPlan.Storey> Storeys = [];

    static int Index(List<MapPlan.Storey> s, double hips) { int k = 0; for (int i = 0; i < s.Count; i++) if (hips > s[i].From) k = i; return k; }

    /// <summary>Splits the heights that players walk on into at most n storeys.</summary>
    public static MapPlan Suggest(IReadOnlyList<Vector3> reach, IReadOnlyList<char> keys)
    {
        var lev = reach.GroupBy(p => (int)Math.Floor(p.Y / 500)).ToDictionary(g => g.Key, g => g.Count()); if (lev.Count == 0 || keys.Count == 1) return new() { Storeys = [new('1', -100000)] }; int lo = lev.Keys.Min(), hi = lev.Keys.Max(); var cuts = new List<(int y, double score)>();
        for (int y = lo + 4; y <= hi - 1; y++) { double here = lev.GetValueOrDefault(y) + lev.GetValueOrDefault(y - 1), above = lev.Where(l => l.Key >= y).Sum(l => l.Value), below = lev.Where(l => l.Key < y).Sum(l => l.Value); if (Math.Min(above, below) < reach.Count * .04) continue; cuts.Add((y, Math.Min(above, below) - 3 * here)); }
        var pick = new List<int>(); foreach (var (y, sc) in cuts.OrderByDescending(c => c.score)) if (sc > 0 && pick.Count < keys.Count - 1 && pick.TrueForAll(p => Math.Abs(p - y) >= 6)) pick.Add(y); pick.Sort();
        // the storey most players start on is 1, one below it is B
        var starts = new List<int> { -100000 }; starts.AddRange(pick.Select(p => p * 500)); var k = keys.Contains('B') && starts.Count == keys.Count ? keys.ToList() : keys.Where(c => c != 'B').Take(starts.Count).ToList(); while (starts.Count > k.Count) starts.RemoveAt(starts.Count - 1); return new() { Storeys = starts.Select((s, i) => new MapPlan.Storey(k[i], s)).ToList() };
    }

    public static MiniMap Make(MapDoc d, MapPlan plan, IReadOnlyList<Vector3> reach)
    {
        var m = new MiniMap(); m.Storeys.AddRange(plan.Storeys.OrderBy(s => s.From)); if (reach.Count == 0) throw new MapError("the mini map needs collision and spawns: nobody can walk on this map yet"); const int cap = 512, margin = 3, ss = 4;
        float x0 = reach.Min(p => p.X) - 480, x1 = reach.Max(p => p.X) + 480, z0 = reach.Min(p => p.Z) - 480, z1 = reach.Max(p => p.Z) + 480; m.Scale = Math.Max(253, Math.Ceiling(Math.Max(x1 - x0, z1 - z0) / (cap - 2 * margin))); int Side(double w) => (int)Math.Min(cap, Math.Max(32, 4 * Math.Ceiling((w / m.Scale + 2 * margin) / 4))); m.W = Side(x1 - x0); m.H = Side(z1 - z0);
        double ox = (x0 + x1) / 2 - m.W * m.Scale / 2, oz = (z0 + z1) / 2 - m.H * m.Scale / 2; int ax = (int)Math.Round(ox + 8 * m.Scale), az = (int)Math.Round(oz + 8 * m.Scale); m.B = [8, 8, ax, az, m.W - 8, m.H - 8, (int)Math.Round(ax + (m.W - 16) * m.Scale), (int)Math.Round(az + (m.H - 16) * m.Scale)];
        double Tx(double x) => 8 + (x - ax) / m.Scale; double Tz(double z) => 8 + (z - az) / m.Scale; var faces = d.All<ColObj>().Where(c => c.From >= 0).SelectMany(c => c.Faces).Where(f => Surface.Holds(f.Mat) && Math.Abs(f.N.Y) < .5).ToList(); int sw = m.W * ss, sh = m.H * ss;
        var ground = d.All<ColObj>().Where(c => c.From >= 0).SelectMany(c => c.Faces).Where(f => Surface.Holds(f.Mat)).ToList(); var floor = Solid.Of(ground); var col = new List<(float y, int tri)>(); bool Deep(V3 p, double y) { floor.Column((float)p.X + .31f, (float)p.Z + .27f, col); foreach (var (h, t) in col) if (floor.N[t].Y > .35f && h < y + 200) return y - h > 2000; return true; }
        for (int si = 0; si < m.Storeys.Count; si++)
        {
            var on = reach.Where(p => Index(m.Storeys, p.Y + Hips) == si).ToList(); var walls = new List<(double x0, double z0, double x1, double z1)>();
            var foot = new Dictionary<(int, int), List<float>>(); foreach (var p in on) { var k = ((int)MathF.Floor(p.X / 750), (int)MathF.Floor(p.Z / 750)); if (!foot.TryGetValue(k, out var l)) foot[k] = l = []; l.Add(p.Y); }
            // heights of the storey that many places share
            var lev = on.GroupBy(p => (int)MathF.Round(p.Y / 100) * 100).Where(g => g.Count() >= 12).Select(g => g.Key).ToList();
            foreach (var f in faces)
            {
                double lo = f.V.Min(p => p.Y), hi = f.V.Max(p => p.Y); foreach (var y in lev)
                {
                    double c = y + Chest; if (lo >= c || hi <= c) continue; var q = new List<V3>(); for (int i = 0; i < f.V.Length; i++) { var a = f.V[i]; var b = f.V[(i + 1) % f.V.Length]; if ((a.Y - c) * (b.Y - c) < 0) q.Add(a + (b - a) * ((c - a.Y) / (b.Y - a.Y))); } if (q.Count != 2) continue; double L = Math.Sqrt((q[1].X - q[0].X) * (q[1].X - q[0].X) + (q[1].Z - q[0].Z) * (q[1].Z - q[0].Z)); if (L < 20) continue;
                    // only what stands beside a place of this height
                    int n = Math.Max(1, (int)(L / 250)); int run = -1; for (int i = 0; i <= n; i++) { bool near = false; if (i < n) { double t = (i + .5) / n, px = q[0].X + (q[1].X - q[0].X) * t, pz = q[0].Z + (q[1].Z - q[0].Z) * t; int gx = (int)Math.Floor(px / 750), gz = (int)Math.Floor(pz / 750); for (int u = -1; u <= 1 && !near; u++) for (int v = -1; v <= 1 && !near; v++) if (foot.TryGetValue((gx + u, gz + v), out var l)) foreach (var h in l) if (Math.Abs(h - y) < 160) { near = true; break; } } if (near) { if (run < 0) run = i; } else if (run >= 0) { double t0 = (double)run / n, t1 = (double)i / n; walls.Add((q[0].X + (q[1].X - q[0].X) * t0, q[0].Z + (q[1].Z - q[0].Z) * t0, q[0].X + (q[1].X - q[0].X) * t1, q[0].Z + (q[1].Z - q[0].Z) * t1)); run = -1; } }
                }
            }
            // open edges of an upper floor: a line where it goes down two metres or more
            if (si > 0) foreach (var f in ground) if (V3.Newell(f.V).Unit.Y > .9) for (int i = 0; i < f.V.Length; i++)
                    {
                        var a = f.V[i]; var b = f.V[(i + 1) % f.V.Length]; if (Math.Abs(a.Y - b.Y) > 30 || !lev.Exists(y => Math.Abs(a.Y - y) < 160)) continue; var e = new V3(b.X - a.X, 0, b.Z - a.Z); double L = e.Length; if (L < 100) continue; var o = new V3(-e.Z / L, 0, e.X / L); int n = Math.Max(1, (int)(L / 250)), run = -1;
                        for (int k = 0; k <= n; k++) { bool open = false; if (k < n) { var p = a + e * ((k + .5) / n); open = Deep(p + o * 150, a.Y) && !Deep(p - o * 150, a.Y) || Deep(p - o * 150, a.Y) && !Deep(p + o * 150, a.Y); int gx = (int)Math.Floor(p.X / 750), gz = (int)Math.Floor(p.Z / 750); if (open) { open = false; for (int u = -1; u <= 1; u++) for (int v = -1; v <= 1; v++) if (foot.ContainsKey((gx + u, gz + v))) open = true; } } if (open) { if (run < 0) run = k; } else if (run >= 0) { var q = a + e * ((double)run / n); var r = a + e * ((double)k / n); walls.Add((q.X, q.Z, r.X, r.Z)); run = -1; } }
                    }
            // rooms nobody gets into: what the walkers' ground does not flood through the walls
            var wall = new bool[sw * sh]; foreach (var w in walls) Raster(wall, sw, sh, Tx(w.x0) * ss, Tz(w.z0) * ss, Tx(w.x1) * ss, Tz(w.z1) * ss, 1.6); var free = new byte[sw * sh]; var st = new Stack<int>();
            void Seed(int i) { if (!wall[i] && free[i] == 0) { free[i] = 1; st.Push(i); } } foreach (var p in on) { int x = (int)(Tx(p.X) * ss), z = (int)(Tz(p.Z) * ss); if (x >= 0 && z >= 0 && x < sw && z < sh) Seed(z * sw + x); } for (int x = 0; x < sw; x++) { Seed(x); Seed((sh - 1) * sw + x); } for (int z = 0; z < sh; z++) { Seed(z * sw); Seed(z * sw + sw - 1); }
            while (st.TryPop(out int i)) { int x = i % sw, z = i / sw; if (x > 0) Seed(i - 1); if (x < sw - 1) Seed(i + 1); if (z > 0) Seed(i - sw); if (z < sh - 1) Seed(i + sw); }
            // closed areas of a real size are blocks, crumbs between two faces of a wall are not
            var solid = new bool[sw * sh]; for (int s = 0; s < free.Length; s++) { if (free[s] != 0 || wall[s]) continue; var a = new List<int>(); free[s] = 2; st.Push(s); while (st.TryPop(out int i)) { a.Add(i); int x = i % sw, z = i / sw; void Go(int j) { if (free[j] == 0 && !wall[j]) { free[j] = 2; st.Push(j); } } if (x > 0) Go(i - 1); if (x < sw - 1) Go(i + 1); if (z > 0) Go(i - sw); if (z < sh - 1) Go(i + sw); } if (a.Count >= 3 * ss * ss) foreach (var i in a) { int x = i % sw, z = i / sw; for (int u = -2; u <= 2; u++) for (int v = -2; v <= 2; v++) if (x + u >= 0 && z + v >= 0 && x + u < sw && z + v < sh) solid[(z + v) * sw + x + u] = true; } }
            var pic = new byte[m.W * m.H]; foreach (var w in Join(walls)) Ink(pic, m.W, m.H, Tx(w.x0), Tz(w.z0), Tx(w.x1), Tz(w.z1)); byte[] step = [0, 9, 15, 23, 35, 47, 63, 79, 93]; for (int z = 0; z < m.H; z++) for (int x = 0; x < m.W; x++) { int c = 0; for (int u = 0; u < ss; u++) for (int v = 0; v < ss; v++) if (solid[(z * ss + v) * sw + x * ss + u]) c++; if (c == 0) continue; int val = c * BlockInk / (ss * ss); byte best = step.MinBy(s => Math.Abs(s - val)); pic[z * m.W + x] = c * 2 >= ss * ss ? best : Math.Max(pic[z * m.W + x], best); }
            m.Pics[m.Storeys[si].Key] = pic;
        }
        foreach (var l in d.All<LadderObj>().Where(l => l.OnMap).Take(StageScript.MaxMarks)) { int a = Index(m.Storeys, l.Base.Y + 1), b = Index(m.Storeys, l.Base.Y + l.Height + 1); m.Mark(m.Storeys[a].Key, Tx(l.Base.X), Tz(l.Base.Z), true); if (b != a) m.Mark(m.Storeys[b].Key, Tx(l.Base.X), Tz(l.Base.Z), false); }
        return m;
    }

    static readonly byte[,] Up = { { 0, 9, 95, 9, 0 }, { 0, 69, 95, 69, 0 }, { 47, 95, 95, 95, 47 } };
    void Mark(char key, double x, double y, bool up)
    {
        var p = Pics[key]; (int d, int a, int b)? best = null; for (int dy = -6; dy <= 6; dy++) for (int dx = -6; dx <= 6; dx++) { int a = (int)Math.Round(x) - 2 + dx, b = (int)Math.Round(y) - 1 + dy; if (a < 1 || b < 1 || a + 6 > W || b + 4 > H) continue; bool clear = true; for (int v = -1; v < 4 && clear; v++) for (int u = -1; u < 6 && clear; u++) clear = p[(b + v) * W + a + u] == 0; if (clear && (best == null || dx * dx + dy * dy < best.Value.d)) best = (dx * dx + dy * dy, a, b); }
        if (best is { } g) for (int v = 0; v < 3; v++) for (int u = 0; u < 5; u++) p[(g.b + v) * W + g.a + u] = Math.Max(p[(g.b + v) * W + g.a + u], Up[up ? v : 2 - v, u]);
    }

    static void Raster(bool[] g, int w, int h, double x0, double y0, double x1, double y1, double r)
    {
        int n = Math.Max(1, (int)(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) * 2)); for (int i = 0; i <= n; i++) { double x = x0 + (x1 - x0) * i / n, y = y0 + (y1 - y0) * i / n; for (int v = (int)Math.Floor(y - r); v <= y + r; v++) for (int u = (int)Math.Floor(x - r); u <= x + r; u++) if (u >= 0 && v >= 0 && u < w && v < h && (u + .5 - x) * (u + .5 - x) + (v + .5 - y) * (v + .5 - y) <= r * r) g[v * w + u] = true; }
    }

    /// <summary>Straight walls along an axis: faces of one wall become one line, short gaps close.</summary>
    static List<(double x0, double z0, double x1, double z1)> Join(List<(double x0, double z0, double x1, double z1)> l)
    {
        var o = new List<(double, double, double, double)>(); var ax = new List<(bool alongX, double c, double a, double b)>();
        foreach (var w in l) { double dx = Math.Abs(w.x1 - w.x0), dz = Math.Abs(w.z1 - w.z0); if (dz <= Math.Max(25, .09 * dx)) ax.Add((true, (w.z0 + w.z1) / 2, Math.Min(w.x0, w.x1), Math.Max(w.x0, w.x1))); else if (dx <= Math.Max(25, .09 * dz)) ax.Add((false, (w.x0 + w.x1) / 2, Math.Min(w.z0, w.z1), Math.Max(w.z0, w.z1))); else o.Add(w); }
        foreach (var g in ax.GroupBy(a => a.alongX))
        {
            var left = g.OrderBy(a => a.c).ToList(); var done = new List<(double c, double a, double b)>();
            foreach (var w in left) { int k = done.FindIndex(q => Math.Abs(q.c - w.c) <= 460 && w.a <= q.b + 600 && w.b >= q.a - 600); if (k < 0) { done.Add((w.c, w.a, w.b)); continue; } var e = done[k]; double overlap = Math.Min(e.b, w.b) - Math.Max(e.a, w.a); if (Math.Abs(e.c - w.c) > 60 && overlap < .5 * Math.Min(e.b - e.a, w.b - w.a)) { done.Add((w.c, w.a, w.b)); continue; } done[k] = ((e.c * (e.b - e.a) + w.c * (w.b - w.a)) / (e.b - e.a + w.b - w.a), Math.Min(e.a, w.a), Math.Max(e.b, w.b)); }
            foreach (var (c, a, b) in done) if (b - a >= 420) o.Add(g.Key ? (a, c, b, c) : (c, a, c, b));
        }
        return o;
    }

    static void Ink(byte[] p, int W, int H, double x0, double y0, double x1, double y1)
    {
        void Put(int x, int y, byte v) { if (x >= 0 && y >= 0 && x < W && y < H) p[y * W + x] = Math.Max(p[y * W + x], v); }
        if (Math.Abs(y1 - y0) < 1e-9) { int u = (int)Math.Round(y0); for (int x = (int)Math.Round(x0) - 1; x < (int)Math.Round(x1) + 1; x++) { Put(x, u - 1, LineInk); Put(x, u, LineInk); } return; } if (Math.Abs(x1 - x0) < 1e-9) { int u = (int)Math.Round(x0); for (int y = (int)Math.Round(y0) - 1; y < (int)Math.Round(y1) + 1; y++) { Put(u - 1, y, LineInk); Put(u, y, LineInk); } return; }
        double L = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)); if (L < 1.7) return; double dx = (x1 - x0) / L, dy = (y1 - y0) / L; for (int y = (int)Math.Min(y0, y1) - 2; y <= Math.Max(y0, y1) + 2; y++) for (int x = (int)Math.Min(x0, x1) - 2; x <= Math.Max(x0, x1) + 2; x++) { double px = x + .5 - x0, py = y + .5 - y0, t = Math.Clamp(px * dx + py * dy, 0, L), q = Math.Sqrt((px - dx * t) * (px - dx * t) + (py - dy * t) * (py - dy * t)), c = Math.Clamp(1.4 - q, 0, 1); if (c > .2) Put(x, y, c > .6 ? LineInk : (byte)15); }
    }

    // ---------------------------------------------------------------- the files of the stage
    /// <summary>The commands that make the map of the pause menu: one of their own online, an object in the missions.</summary>
    static IEnumerable<Tok> Of(Gcx g) => g.Commands(StageScript.MapCmd).Concat(g.Blocks().SelectMany(b => b).Where(t => t.Is(StageScript.Chara, 0x8B442F)));

    static (string la, string tex)? Files(Stage st) { foreach (var n in st.Scripts) { try { var g = new Gcx(st.Files[n]); foreach (var t in Of(g)) if (t.Opt('m')?.Args.FirstOrDefault()?.Hash is { } h && st.All().FirstOrDefault(f => f.name.EndsWith(".la2") && Hash.Str24(f.name[..^4]) == h) is { name: not null } la && la.data.Length > 60) { uint c = BitConverter.ToUInt32(la.data, 56) & 0xFFFFFF; if (st.All().FirstOrDefault(f => f.name.EndsWith(".txp") && Hash.Str24(f.name[..^4]) == c) is { name: not null } tx) return (la.name, tx.name); } } catch (Exception e) when (e is FormatException or IndexOutOfRangeException or ArgumentException) { } } return null; }

    /// <summary>Storeys that the layout of the stage has pictures for.</summary>
    public static List<char> Keys(Stage st) { if (Files(st) is not { } f) return []; var l = new Layout(st.Get(f.la)!); return "B123".Where(k => l.Find(Element[k]) != null).ToList(); }

    public static MapPlan? Now(Stage st) { foreach (var n in st.Scripts) try { foreach (var t in Of(new Gcx(st.Files[n]))) { var l = "B123".Where(k => t.Opt(k) != null).Select(k => new MapPlan.Storey(k, t.Opt(k)!.Args[0].Num ?? 0)).ToList(); return new() { Storeys = l.Count > 0 ? l : [new('1', -100000)] }; } } catch (Exception e) when (e is FormatException or IndexOutOfRangeException or ArgumentException) { } return null; }

    public void Put(Stage st, IEnumerable<Gcx> scripts)
    {
        if (Files(st) is not { } f) throw new MapError("this stage has no mini map to replace"); var l = new Layout([.. st.Get(f.la)!]); var pics = new Dictionary<uint, (byte[] a, int w, int h)>();
        foreach (var (k, p) in Pics)
        {
            var o = l.Find(Element[k]) ?? throw new MapError("the mini map of this stage has no picture for storey {0}", k); int a = 0, b = 0, c = W, e = H;
            if (k != '1') { int l0 = W, t0 = H, r0 = -1, b0 = -1; for (int i = 0; i < p.Length; i++) if (p[i] != 0) { int x = i % W, y = i / W; l0 = Math.Min(l0, x); r0 = Math.Max(r0, x); t0 = Math.Min(t0, y); b0 = Math.Max(b0, y); } if (r0 < 0) (c, e) = (32, 16); else { a = Math.Max(l0 - 3, 0); b = Math.Max(t0 - 3, 0); c = Math.Min(W, a + 4 * ((r0 + 7 - a) / 4)); e = Math.Min(H, b + 4 * ((b0 + 7 - b) / 4)); a = c - (c - a) / 4 * 4; b = e - (e - b) / 4 * 4; } }
            var q = new byte[(c - a) * (e - b)]; for (int y = b; y < e; y++) Array.Copy(p, y * W + a, q, (y - b) * (c - a), c - a); pics[l.Frame(o)] = (q, c - a, e - b); l.Size(o, c - a, e - b); l.Place(o, 356 - W / 2.0, 136 - H / 2.0); if (l.ById(o.Par) is { } g) l.Place(g, a, b);
        }
        st.Put(f.la, l.B); st.Put(f.tex, Pictures(st.Get(f.tex)!, pics));
        foreach (var g in scripts) foreach (var t in Of(g)) { t.SetOpt('b', B); t.Opts.RemoveAll(o => o.Kind == 0x50 && "B123".Contains((char)o.Raw[0])); int at = t.Opts.FindLastIndex(o => o.Kind == 0x50 && (o.Raw[0] == 'b' || o.Raw[0] == 'm')) + 1; if (Storeys.Count > 1) t.Opts.InsertRange(at, Storeys.Select(s => Tok.Option(s.Key, s.From))); }
    }

    /// <summary>The texture file with other storey pictures; the rest keeps its bytes.</summary>
    static byte[] Pictures(byte[] b, Dictionary<uint, (byte[] a, int w, int h)> pics)
    {
        var r = new Bin(b); int n = r.I32(8), tt = r.I32(12), nf = r.I32(16), ft = r.I32(20); var o = new Buf(); o.Add(b.AsSpan(0, ft + 0x30 * nf)); var fresh = new Dictionary<int, (byte[] a, int w, int h, int lw, int lh)>();
        for (int i = 0; i < nf; i++) { int f = ft + 0x30 * i; if (!pics.TryGetValue(r.U32(f + 4), out var p)) continue; int lw = Math.Max(3, (int)Math.Ceiling(Math.Log2(p.w))), lh = Math.Max(3, (int)Math.Ceiling(Math.Log2(p.h))); fresh[(r.I32(f + 20) - tt) / 16] = (p.a, p.w, p.h, lw, lh); o.Set32(f + 12, p.h << 16 | p.w); o.SetF(f + 28, .5 / (1 << lw)); o.SetF(f + 32, .5 / (1 << lh)); o.SetF(f + 36, (p.w - 1.0) / (1 << lw)); o.SetF(f + 40, (p.h - 1.0) / (1 << lh)); }
        for (int i = 0; i < n; i++)
        {
            int e = tt + 16 * i; uint dims = r.U32(e), fmt = r.U32(e + 4); int po = r.I32(e + 8), co = r.I32(e + 12); byte[] data, pal;
            if (fresh.TryGetValue(i, out var p))
            {
                var lev = new List<byte> { 0 }; lev.AddRange(p.a.Distinct().Where(v => v != 0).Order()); if (lev.Count > 16) lev = [.. lev.Take(16)]; int bw = (p.w + 31) / 32 * 32, h8 = (p.h + 7) / 8 * 8; var q = new byte[bw / 2 * h8]; for (int y = 0; y < p.h; y++) for (int x = 0; x < p.w; x++) { int v = Math.Max(0, lev.IndexOf(p.a[y * p.w + x])); q[y * bw / 2 + x / 2] |= (byte)(v << (4 * (x & 1))); }
                var m = new MemoryStream(); using (var z = new System.IO.Compression.ZLibStream(m, System.IO.Compression.CompressionLevel.SmallestSize, true)) z.Write(Txp.Swizzle(q, bw / 2, h8)); data = [.. BitConverter.GetBytes((int)m.Length), .. m.ToArray()]; pal = new byte[64]; for (int k = 0; k < 16; k++) { pal[4 * k] = pal[4 * k + 1] = pal[4 * k + 2] = 255; pal[4 * k + 3] = k < lev.Count ? lev[k] : (byte)0; } dims = (uint)(bw | p.lw << 12 | h8 << 16) | (uint)p.lh << 28; fmt = 0x20004;
            }
            else { data = (fmt & 0x20000) != 0 ? r.Bytes(po, 4 + r.I32(po)) : r.Bytes(po, co - po); pal = r.Bytes(co, (fmt & 15) == 4 ? 64 : 1024); }
            o.Pad(16); int np = o.Length; o.Add(data).Pad(16); o.Set32(e, dims); o.Set32(e + 4, fmt); o.Set32(e + 8, np); o.Set32(e + 12, o.Length); o.Add(pal);
        }
        return o.Pad(16).ToArray();
    }

    /// <summary>Screen layout file (.la2): only what a mini map needs.</summary>
    sealed class Layout
    {
        public sealed class Obj { public uint Hash; public int Id, Par; public Dictionary<int, int> Part = []; }
        public readonly byte[] B; readonly Bin _r; readonly List<Obj> _o = []; readonly int _ft;
        public Layout(byte[] b)
        {
            B = b; _r = new Bin(b); if (_r.U32(0) != 0x10008) throw new FormatException("unknown layout file"); int h1 = _r.I32(4), at = h1 + 44, n = _r.U16(h1); for (int i = 0; i < n; i++) { _o.Add(new Obj { Hash = _r.U32(at), Id = _r.U16(at + 8), Par = _r.U16(at + 10) }); at += 20 + 4 * _r.U16(at + 16); }
            at = _r.I32(8) + 4; foreach (var o in _o) { int k = at + 4, e = at + _r.U16(at + 2); while (k < e && _r.U16(k) != 0 && _r.U16(k + 2) >= 4) { o.Part[_r.U16(k)] = k; k += _r.U16(k + 2); } at = e; } _ft = _r.I32(28);
        }
        public Obj? Find(uint hash) => _o.Find(o => o.Hash == hash && o.Part.ContainsKey(7) && o.Part.ContainsKey(5) && o.Part.ContainsKey(3)); public Obj? ById(int id) => _o.Find(o => o.Id == id && o.Part.ContainsKey(3));
        public uint Frame(Obj o) => _r.U32(_ft + 4 + 8 * ((int)_r.U32(o.Part[7] + 4) - 1)); void S16(int at, double v) => BitConverter.TryWriteBytes(B.AsSpan(at, 2), (short)Math.Round(v));
        public void Place(Obj o, double x, double y) { int p = o.Part[3] + 12; S16(p, x * 16); S16(p + 2, y * 16); } public void Size(Obj o, int w, int h) { int p = o.Part[5] + 8; S16(p, w * 16); S16(p + 2, h * 16); }
    }

    public Picture Picture(char k) { var p = Pics[k]; var b = new byte[4 * p.Length]; for (int i = 0; i < p.Length; i++) { b[4 * i] = b[4 * i + 1] = b[4 * i + 2] = 255; b[4 * i + 3] = (byte)Math.Min(255, p[i] * 2.6); } return new(W, H, b); }
}
