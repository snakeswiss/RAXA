// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>Finds what a player can do on the collision: where he gets to, which railings and ledges he can hang from, where walls end.</summary>
public sealed class Finder
{
    const float Step = 250, Eye = 900;
    readonly Solid _hold; readonly List<ColFace> _faces;
    /// <summary>Places a body gets to on foot, by climbing 1 m, by ladder or by falling.</summary>
    public readonly List<Vector3> Reach = [];
    readonly Dictionary<(int, int), List<int>> _near = [];

    /// <summary>widest: when the start stands nowhere, as on a new map, take the largest ground there is.</summary>
    public Finder(MapDoc d, CancellationToken stop = default, bool widest = false)
    {
        _faces = d.All<ColObj>().Where(c => c.From >= 0).SelectMany(c => c.Faces).ToList(); _hold = Solid.Of(_faces, Surface.Holds); var ladders = d.All<LadderObj>().Select(l => (l.Base.F, (l.Base + Item.Way(l.Yaw!.Value) * 600 + new V3(0, l.Height, 0)).F)).ToList();
        var spawns = d.All<PlaceObj>().Where(p => PlaceNames.Find(p.P.Name, out int l, out _) && PlaceNames.IsSpawn(l)).Select(p => p.P.Pos.F).ToList();
        if (d.Mission is { } m) Flood(d.All<PlaceObj>().Where(p => p.P.Name == m.Start && m.Start != 0).Select(p => p.P.Pos.F).Concat(d.All<ThingObj>().Where(t => t.Kind == ThingKind.Start).Select(t => t.Pos.F)).ToList(), ladders, stop); else Flood(spawns, ladders, stop);
        if (widest && Reach.Count < 200 && d.Mission != null) { Reach.Clear(); Flood(spawns, ladders, stop); } if (widest && Reach.Count < 200) Widest(ladders, stop);
        for (int i = 0; i < Reach.Count; i++) { var k = ((int)MathF.Floor(Reach[i].X / 500), (int)MathF.Floor(Reach[i].Z / 500)); if (!_near.TryGetValue(k, out var l)) _near[k] = l = []; l.Add(i); }
    }

    /// <summary>A reached place within r of a point (r up to 500).</summary>
    public bool Near(Vector3 p, float r)
    {
        int x = (int)MathF.Floor(p.X / 500), z = (int)MathF.Floor(p.Z / 500); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (_near.TryGetValue((x + i, z + j), out var l)) foreach (var k in l) if (Vector3.DistanceSquared(Reach[k], p) < r * r) return true; return false;
    }

    readonly Dictionary<int, HashSet<(int x, int y, int z)>> _rooms = [];
    static (int x, int y, int z) Cell(Vector3 p) => ((int)MathF.Round(p.X / Step), (int)MathF.Round(p.Y / Step), (int)MathF.Round(p.Z / Step));
    /// <summary>A soldier walks in a straight line from stop to stop: the places in between on which he gets round everything in his way. Null when there is no way.</summary>
    public List<Vector3>? Way(Vector3 a, Vector3 b) => Way(a, b, 470) ?? Way(a, b, 400) ?? Way(a, b, 330);
    List<Vector3>? Way(Vector3 a, Vector3 b, int body)
    {
        if (!_rooms.TryGetValue(body, out var roomy)) { _rooms[body] = roomy = []; foreach (var p in Reach) { bool room = true; foreach (float h in new[] { 400f, Eye }) for (int k = 0; k < 16 && room; k++) room = !_hold.Cast(p + new Vector3(0, h, 0), Item.Way(k * 22.5).F, body, out _, out _); if (room) roomy.Add(Cell(p)); } }
        (int x, int y, int z)? At(int x, int y, int z) { for (int d = 0; d < 3; d++) foreach (int s in new[] { -d, d }) if (roomy.Contains((x, y + s, z))) return (x, y + s, z); return null; } Vector3 P((int x, int y, int z) c) => new(c.x * Step, c.y * Step, c.z * Step);
        if (roomy.Count == 0) return null; var from = roomy.MinBy(c => Vector3.DistanceSquared(P(c), a)); var to = roomy.MinBy(c => Vector3.DistanceSquared(P(c), b)); if (Vector3.Distance(P(from), a) > 1500 || Vector3.Distance(P(to), b) > 1500) return null;
        bool Clear((int x, int y, int z) p, (int x, int y, int z) q) { int n = Math.Max(1, 2 * Math.Max(Math.Abs(q.x - p.x), Math.Abs(q.z - p.z))); int y = p.y; for (int i = 1; i <= n; i++) { float t = i / (float)n; if (At((int)MathF.Round(p.x + (q.x - p.x) * t), y, (int)MathF.Round(p.z + (q.z - p.z) * t)) is not { } c) return false; y = c.y; } return Math.Abs(y - q.y) < 2; }
        if (Clear(from, to)) return []; var cost = new Dictionary<(int, int, int), float> { [from] = 0 }; var back = new Dictionary<(int, int, int), (int x, int y, int z)>(); var open = new PriorityQueue<(int x, int y, int z), float>(); open.Enqueue(from, 0);
        while (open.TryDequeue(out var c, out _))
        {
            if (c == to) break; float l = cost[c]; for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) { if (i == 0 && j == 0 || At(c.x + i, c.y, c.z + j) is not { } n || i != 0 && j != 0 && (At(c.x + i, c.y, c.z) == null || At(c.x, c.y, c.z + j) == null)) continue; float m = l + (i != 0 && j != 0 ? 1.414f : 1); if (cost.TryGetValue(n, out float had) && had <= m) continue; cost[n] = m; back[n] = c; open.Enqueue(n, m + MathF.Sqrt((n.x - to.x) * (n.x - to.x) + (n.z - to.z) * (n.z - to.z))); }
        }
        if (!back.ContainsKey(to)) return null; var l0 = new List<(int x, int y, int z)> { to }; while (l0[^1] != from) l0.Add(back[l0[^1]]); l0.Reverse(); var o = new List<Vector3>();
        for (int i = 0; i < l0.Count - 1;) { int k = l0.Count - 1; while (k > i + 1 && !Clear(l0[i], l0[k])) k--; i = k; if (i < l0.Count - 1) o.Add(Reach.MinBy(r => Vector3.DistanceSquared(r, P(l0[i])))); } return o;
    }

    void Widest(List<(Vector3 foot, Vector3 top)> ladders, CancellationToken stop)
    {
        var best = Reach.ToList(); var seen = new HashSet<(int, int, int)>(); (int, int, int) K(Vector3 p) => ((int)MathF.Floor(p.X / 1000), (int)MathF.Round(p.Y / 1000), (int)MathF.Floor(p.Z / 1000)); int tries = 0;
        foreach (var f in _faces.Where(f => Surface.Holds(f.Mat)).Select(f => (f, n: (f.V[1] - f.V[0]).Cross(f.V[^1] - f.V[0]).F)).Where(x => MathF.Abs(x.n.Y) > .7f * x.n.Length()).OrderByDescending(x => x.n.Length()))
        {
            var c = f.f.V.Aggregate(V3.Zero, (a, b) => a + b) / f.f.V.Length; if (seen.Contains(K(c.F)) || ++tries > 40) continue; Reach.Clear(); Flood([c.F], ladders, stop); foreach (var p in Reach) seen.Add(K(p)); if (Reach.Count > best.Count) best = Reach.ToList(); if (best.Count > 20000) break;
        }
        Reach.Clear(); Reach.AddRange(best);
    }

    void Flood(List<Vector3> starts, List<(Vector3 foot, Vector3 top)> ladders, CancellationToken stop)
    {
        var floors = new Dictionary<(int, int), List<float>>(); var col = new List<(float y, int tri)>();
        List<float> At(int x, int z)
        {
            if (floors.TryGetValue((x, z), out var l)) return l; l = []; _hold.Column(x * Step + 1.3f, z * Step + .7f, col);
            for (int i = 0; i < col.Count; i++) { if (_hold.N[col[i].tri].Y < .5f) continue; float head = float.MaxValue; for (int k = i - 1; k >= 0; k--) if (_hold.N[col[k].tri].Y < 0 || _hold.N[col[k].tri].Y > .5f && col[k].y - col[i].y > 60) { head = col[k].y - col[i].y; break; } if (head > 1100 && (l.Count == 0 || l[^1] - col[i].y > 60)) l.Add(col[i].y); }
            floors[(x, z)] = l; return l;
        }
        // a place right at a wall must not lead to the other side of it
        bool Free(int x, int z, float y) { var p = new Vector3(x * Step + 1.3f, y, z * Step + .7f); foreach (float h in new[] { 400f, Eye }) for (int k = 0; k < 4; k++) if (_hold.Cast(p + new Vector3(0, h, 0), new Vector3(k == 0 ? 1 : k == 1 ? -1 : 0, 0, k == 2 ? 1 : k == 3 ? -1 : 0), 150, out _, out _)) return false; return true; }
        var seen = new HashSet<(int, int, int)>(); var q = new Queue<(int x, int z, float y)>(); void Put(int x, int z, float y) { if (seen.Add((x, z, (int)MathF.Round(y / 30)))) q.Enqueue((x, z, y)); }
        void Start(Vector3 p) { int x = (int)MathF.Round(p.X / Step), z = (int)MathF.Round(p.Z / Step); foreach (var y in At(x, z)) if (y < p.Y + 500) { Put(x, z, y); break; } }
        foreach (var p in starts) Start(p); int n = 0;
        while (q.TryDequeue(out var c))
        {
            if ((++n & 1023) == 0) stop.ThrowIfCancellationRequested(); var o = new Vector3(c.x * Step + 1.3f, c.y, c.z * Step + .7f); Reach.Add(o);
            foreach (var (foot, top) in ladders) if (Vector3.Distance(foot, o) < 700) Start(top + new Vector3(0, 100, 0));
            for (int k = 0; k < 4; k++)
            {
                int x = c.x + (k == 0 ? 1 : k == 1 ? -1 : 0), z = c.z + (k == 2 ? 1 : k == 3 ? -1 : 0); var l = At(x, z); bool fell = false;
                foreach (var y in l)
                {
                    if (y > c.y + 1050) continue; bool up = y > c.y + 350; if (!up && fell) break; float e = MathF.Max(y, c.y) + Eye; var a = new Vector3(o.X, e, o.Z); var b = new Vector3(x * Step + 1.3f, e, z * Step + .7f);
                    if (!up) fell = true; if (_hold.Blocked(a, b, 1) || !up && _hold.Blocked(a with { Y = e - 500 }, b with { Y = e - 500 }, 1)) continue; if (up && _hold.Blocked(o with { Y = c.y + 100 }, a, 1)) continue; if (Free(x, z, y)) Put(x, z, y);
                }
            }
        }
    }

    static float Median(List<float> l) { l.Sort(); return l[l.Count / 2]; }

    /// <summary>Railings (about 1 m high) and open edges with a deep drop behind them that a player can get to.</summary>
    public List<CatchObj> Catches(float drop = 3500, float least = 1000, CancellationToken stop = default)
    {
        var found = new Dictionary<(int kind, int h, int yaw, int d), List<(V3 n, V3 r, double d, float h, List<float> u)>>(); var col = new List<(float y, int tri)>(); int n0 = 0; const float st = 100;
        float Floor(Vector3 p, Func<float, bool> ok, float min = .6f) { _hold.Column(p.X + .31f, p.Z + .27f, col); foreach (var (y, t) in col) if (_hold.N[t].Y > min && ok(y)) return y; return float.NaN; }
        foreach (var f in _faces)
        {
            if ((++n0 & 255) == 0) stop.ThrowIfCancellationRequested(); if (!Surface.Holds(f.Mat)) continue; var m = V3.Newell(f.V); if (m.Length < 1) continue; var nn = m.Unit; if (Math.Abs(nn.Y) > .05) continue; nn = new V3(nn.X, 0, nn.Z).Unit; var r = new V3(nn.Z, 0, -nn.X); double d = f.V.Average(p => p.Dot(nn)), top = f.V.Max(p => p.Y); var us = f.V.Where(p => p.Y > top - 4).Select(p => p.Dot(r)).ToList(); if (us.Count < 2) continue;
            double a = us.Min(), b = us.Max(); if (b - a < 150) continue; var P = new List<(float u, Vector3 p)>(); if (b - a > st) for (double u = a + st / 2; u < b; u += st) P.Add(((float)u, (nn * d + r * u).F)); else P.Add(((float)((a + b) / 2), (nn * d + r * ((a + b) / 2)).F)); var n = nn.F; var rr = r.F;
            foreach (int kind in new[] { 0, 3 })
            {
                var ok = new List<(float u, Vector3 p, float h)>();
                foreach (var (u, p) in P)
                {
                    var q = p - n * (kind == 0 ? 200 : 480); float h = Floor(q, kind == 0 ? y => Math.Abs(y - top) < 70 : y => top - y >= 700 && top - y <= 1620); if (float.IsNaN(h)) continue;
                    if (kind == 0 && float.IsNaN(Floor(p - n * 520, y => Math.Abs(y - top) < 130))) continue; ok.Add((u, p, h));
                }
                if (ok.Count == 0) continue; float mh = Median(ok.ConvertAll(o => o.h)); var good = new List<float>();
                foreach (var (u, p, h) in ok)
                {
                    if (MathF.Abs(h - mh) >= 40) continue; var Q = p with { Y = mh }; bool fine = true;
                    foreach (float o in new[] { 250f, 450f, 650f }) { var w = Q + n * o; float g = float.NaN; _hold.Column(w.X + .31f, w.Z + .27f, col); foreach (var (y, t) in col) if (MathF.Abs(_hold.N[t].Y) > .35f && y < mh + 1700) { g = y; break; } if (!float.IsNaN(g) && mh - g < drop) { fine = false; break; } }
                    if (!fine) continue; foreach (float z in new[] { -400f, -1000, -1600, -2200, -2600, 300, 1000, 1600 }) if (_hold.Blocked(Q + n * 60 + Vector3.UnitY * z, Q + n * 640 + Vector3.UnitY * z)) { fine = false; break; }
                    if (!fine) continue; float th = (float)top - mh;
                    if (kind == 0) { for (float z = 150; z < 1700 && fine; z += 50) fine = !_hold.Blocked(Q - n * 460 + Vector3.UnitY * z, Q + n * 460 + Vector3.UnitY * z); }
                    else { foreach (float z in new[] { th + 120, MathF.Max(1700, th + 400) }) fine &= !_hold.Blocked(Q - n * 460 + Vector3.UnitY * z, Q + n * 460 + Vector3.UnitY * z); var s = Q - n * 660 + Vector3.UnitY * 900; fine &= !_hold.Blocked(s - rr * 250, s + rr * 250); }
                    if (fine && Near(Q - n * (kind == 0 ? 300 : 620), 420)) good.Add(u);
                }
                if (good.Count == 0) continue; var key = (kind, (int)Math.Round(mh / 40), (int)Math.Round(Item.Wrap(Math.Atan2(n.X, n.Z) * 180 / Math.PI)) % 360, (int)Math.Round(d / 40)); if (!found.TryGetValue(key, out var fl)) found[key] = fl = []; fl.Add((nn, r, d, mh, good));
            }
        }
        var o1 = new List<CatchObj>();
        foreach (var (k, l) in found)
        {
            var (n, r, _, _, _) = l[0]; double d = l.Average(x => x.d), h = l.Average(x => x.h); var u = l.SelectMany(x => x.u).Order().ToList(); int s = 0;
            for (int i = 0; i < u.Count; i++) { if (i + 1 < u.Count && u[i + 1] - u[i] <= 160) continue; double a = u[s] - st / 2, b = u[i] + st / 2; s = i + 1; if (b - a < least) continue; var up = new V3(0, h, 0); o1.Add(new CatchObj { Kind = (CatchKind)k.kind, Steps = k.kind == 3 ? 3 : 2, A = n * d + r * a + up, B = n * d + r * b + up }); }
        }
        var keep = new List<CatchObj>();
        foreach (var e in o1.OrderByDescending(e => e.Length)) { var m = e.Position; if (keep.Exists(k => k.Out.Dot(e.Out) > .999 && Math.Abs(k.A.Y - e.A.Y) < 60 && Math.Abs((m - k.A).Dot(k.Out)) < 120 && (m - k.Position).Length < (k.Length + e.Length) / 2 - 150)) continue; keep.Add(e); }
        return keep;
    }

    /// <summary>Free wall ends on every storey a player walks on, as corner nodes that are not there yet.</summary>
    public List<ColCorner> Corners(IEnumerable<ColCorner> old, Func<uint> id, CancellationToken stop = default)
    {
        var have = old.Select(c => c.Center.F).ToList(); var res = new List<ColCorner>(); var level = Reach.GroupBy(p => (int)MathF.Round(p.Y / 10) * 10).Where(g => g.Count() >= 40).OrderByDescending(g => g.Count()).Select(g => g.Key).ToList(); var keep = new List<int>(); foreach (var y in level) if (keep.TrueForAll(k => Math.Abs(k - y) > 40)) keep.Add(y);
        var walls = new List<(V3 n, double d, double lo, double hi, double a, double b)>();
        foreach (var f in _faces) { if (!Surface.Holds(f.Mat)) continue; var m = V3.Newell(f.V); if (m.Length < 1) continue; var n = m.Unit; if (Math.Abs(n.Y) > .2) continue; n = new V3(n.X, 0, n.Z).Unit; var t = new V3(n.Z, 0, -n.X); double a = f.V.Min(p => p.Dot(t)), b = f.V.Max(p => p.Dot(t)); if (b - a > 20) walls.Add((n, f.V.Average(p => new V3(p.X, 0, p.Z).Dot(n)), f.V.Min(p => p.Y), f.V.Max(p => p.Y), a, b)); }
        foreach (var yk in keep)
        {
            stop.ThrowIfCancellationRequested(); var near = Reach.Where(p => MathF.Abs(p.Y - yk) <= 20).Select(p => p.Y).ToList(); if (near.Count == 0) continue; float y0 = MathF.Round(Median(near)); double lo = y0 + 720, hi = y0 + 1300;
            var seg = walls.Where(w => w.lo <= lo + 1 && w.hi >= hi - 1).Select(w => (k: (int)Math.Round(Math.Atan2(w.n.X, w.n.Z) * 180 / Math.PI / 2), w)).OrderBy(x => x.k).ThenBy(x => Math.Round(x.w.d / 60)).ThenBy(x => x.w.a).ToList();
            var line = new List<(int k, V3 n, double d, double a, double b)>(); foreach (var (k, w) in seg) { if (line.Count > 0 && line[^1] is var q && q.k == k && Math.Abs(q.d - w.d) < 60 && w.a <= q.b + 30) line[^1] = q with { b = Math.Max(q.b, w.b) }; else line.Add((k, w.n, w.d, w.a, w.b)); }
            var ends = line.Select(l => { var t = new V3(l.n.Z, 0, -l.n.X); return (p: l.n * l.d + t * l.a, q: l.n * l.d + t * l.b, l.n, t); }).ToList(); var grid = new Dictionary<(int, int), List<int>>();
            for (int i = 0; i < ends.Count; i++) { var (p, q, _, _) = ends[i]; for (int x = (int)Math.Floor((Math.Min(p.X, q.X) - 300) / 2000); x <= Math.Floor((Math.Max(p.X, q.X) + 300) / 2000); x++) for (int z = (int)Math.Floor((Math.Min(p.Z, q.Z) - 300) / 2000); z <= Math.Floor((Math.Max(p.Z, q.Z) + 300) / 2000); z++) { if (!grid.TryGetValue((x, z), out var g)) grid[(x, z)] = g = []; g.Add(i); } }
            bool Shut(V3 p, double r) { if (!grid.TryGetValue(((int)Math.Floor(p.X / 2000), (int)Math.Floor(p.Z / 2000)), out var g)) return false; foreach (var i in g) { var (a, b, _, _) = ends[i]; var ab = b - a; double k = Math.Clamp((p - a).Dot(ab) / Math.Max(ab.Dot(ab), 1e-9), 0, 1); if ((a + ab * k - p).Length < r) return true; } return false; }
            foreach (var (p, q, n, t) in ends)
            {
                double L = (q - p).Length; if (L < 450) continue; bool Free(V3 e, V3 dr) => !Shut(e + n * 320 + dr * 320, 260) && !Shut(e + n * 330 - dr * 330, 250); bool fp = Free(p, -t), fq = Free(q, t); if (!fp && !fq) continue;
                foreach (var c in WallCorner.Wall(() => 0, p, q, y0, n, fp, fq)) { var way = Item.Way(c.Yaw / 65536.0 * 360).F; var at = c.Center.F; if (!Near(at with { Y = y0 } + way * 350, 330)) continue; if (have.Exists(h => MathF.Abs(h.X - at.X) < 350 && MathF.Abs(h.Y - at.Y) < 300 && MathF.Abs(h.Z - at.Z) < 350)) continue; c.Id = id(); have.Add(at); res.Add(c); }
            }
        }
        return res;
    }
}
