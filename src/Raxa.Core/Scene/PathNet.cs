// SPDX-License-Identifier: GPL-2.0-or-later
using System.Buffers.Binary;
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>The way net of the soldiers: rectangles of floor, the openings between them, and the shortest way from each one to every other (.nav), with the areas that are searched one by one (.zon).</summary>
public sealed class PathNet
{
    /// <summary>Pieces of floor that a map gets at most; the file grows with their square.</summary>
    public static int Limit = 340;
    const float Step = 250, Body = 479, Fits = 455; const int Most = 4000;
    /// <summary>A piece of floor: cells X0 to X1 and Z0 to Z1 of one sheet.</summary>
    public sealed class Piece { public int X0, X1, Z0, Z1, Sheet, Node = -1; public float Lo, Hi; public bool Room; public List<int> Doors = []; public Vector3 Middle => new((X0 + X1) * Step / 2, (Lo + Hi) / 2, (Z0 + Z1) * Step / 2); public int Area => (X1 - X0 + 1) * (Z1 - Z0 + 1); public bool Holds(Vector3 p) { int x = (int)MathF.Round(p.X / Step), z = (int)MathF.Round(p.Z / Step); return x >= X0 && x <= X1 && z >= Z0 && z <= Z1 && p.Y >= Lo - 50 && p.Y <= Hi + 50; } }
    /// <summary>A face between two pieces (B = -1: a wall). The normal looks into A.</summary>
    public sealed class Door { public int A, B = -1; public Vector3 At, N; public float Half, Height; }
    public readonly List<Piece> Pieces = []; public readonly List<Door> Doors = [];
    /// <summary>Pieces that a soldier can walk to from each other carry the same number.</summary>
    public int[] Island = [];

    readonly Solid _hold; readonly List<(int x, int z, float y)> _at = []; readonly List<int[]> _to = []; readonly int[] _sheet; readonly Dictionary<(int s, int x, int z), int> _cell = [];
    struct Cut { public int Front, Back; public Vector3 N; public float D; public int Piece; } readonly List<Cut> _tree = [];

    /// <summary>Gives a stage the ways and the search areas of this map in the place of its own ones.</summary>
    public static void Write(MapDoc d, Stage st, List<string> notes, CancellationToken stop = default)
    {
        var nav = st.Files.Keys.Where(f => f.EndsWith(".nav")).ToList(); if (nav.Count == 0) return; var net = Of(d, stop);
        foreach (var f in nav) { var b = net.Nav(BinaryPrimitives.ReadUInt16LittleEndian(st.Files[f].AsSpan(2))); st.Put(f, b); notes.Add(f + ": " + Tr.T("ways for the soldiers over {0} pieces of floor, {1} bytes", net.Pieces.Count, b.Length)); }
        foreach (var f in st.Files.Keys.Where(f => f.EndsWith(".zon")).ToList()) st.Put(f, net.Zones(st.Files[f]).file);
    }
    /// <summary>Routes on which soldiers search an area: the set and the number of the area for each one.</summary>
    public static Dictionary<uint, (uint set, int area)> Searches(Stage st)
    {
        var o = new Dictionary<uint, (uint, int)>(); var n = st.Scripts.FirstOrDefault(); if (n == null) return o;
        foreach (var a in new GclRun(new Gcx(st.Files[n])).All.Where(a => a.Class == Commander)) if (a.Opt('z') is [{ Kind: Val.Kinds.Name } z, ..]) foreach (var (key, v) in a.Opts) if (key == 'e' && v.Count > 1 && v[0].Kind == Val.Kinds.Number) foreach (var r in v.Skip(1)) if (r.Kind == Val.Kinds.Name) o.TryAdd(r.Name, (z.Name, v[0].N));
        return o;
    }
    /// <summary>The places near the start where the boxes of the comrades stand.</summary>
public static List<uint> Boxes(Stage st) { var n = st.Scripts.FirstOrDefault(); return n == null ? [] : new Gcx(st.Files[n]).Commands(Carton).SelectMany(t => t.Opts).Where(o => o.Kind == 0x50 && o.Raw[0] == 'e').SelectMany(o => o.Args).Where(a => a.Kind == 6).Select(a => a.Hash).Distinct().ToList(); }
    const uint Commander = 0x9B8145, Carton = 0xA890EE;

    public static PathNet Of(MapDoc d, CancellationToken stop = default) => new(Solid.Of(d.All<ColObj>().Where(c => c.From >= 0).SelectMany(c => c.Faces), Surface.Holds), new Finder(d, stop, true).Reach, stop, Rooms(d), d.All<PlaceObj>().FirstOrDefault(p => p.P.Name == d.Mission?.Start)?.P.Pos.F);
    /// <summary>Where the men wait who come after an alarm.</summary>
    static List<Vector3> Rooms(MapDoc d)
    {
var cells = d.All<ColObj>().Where(c => c.Name == SoloMake.Cell).Select(c => c.Bounds()).ToList(); return d.All<RouteObj>().Where(r => r.R.Stops is [{ Act: 6 }]).Select(r => r.R.Stops[0].Pos).Where(p => cells.Exists(c => p.X > c.Lo.X && p.X < c.Hi.X && p.Z > c.Lo.Z && p.Z < c.Hi.Z && p.Y > c.Lo.Y - 500 && p.Y < c.Hi.Y)).Select(p => p.F).ToList();
    }

    public PathNet(Solid hold, IReadOnlyList<Vector3> reach, CancellationToken stop = default, IReadOnlyList<Vector3>? rooms = null, Vector3? start = null)
    {
        _hold = hold; var by = new Dictionary<(int, int), List<int>>();
        foreach (var p in reach) { int x = (int)MathF.Round(p.X / Step), z = (int)MathF.Round(p.Z / Step); if (!by.TryGetValue((x, z), out var l)) by[(x, z)] = l = []; if (l.Exists(i => MathF.Abs(_at[i].y - p.Y) < 40)) continue; l.Add(_at.Count); _at.Add((x, z, p.Y)); }
        Vector3 P(int i, float up) => new(_at[i].x * Step + 1.3f, _at[i].y + up, _at[i].z * Step + .7f);
        for (int i = 0; i < _at.Count; i++)
        {
            if ((i & 1023) == 0) stop.ThrowIfCancellationRequested(); var (x, z, y) = _at[i]; var to = new int[4];
            for (int k = 0; k < 4; k++) { to[k] = -1; if (by.TryGetValue((x + (k == 0 ? 1 : k == 1 ? -1 : 0), z + (k == 2 ? 1 : k == 3 ? -1 : 0)), out var l)) foreach (int j in l) { if (MathF.Abs(_at[j].y - y) > 350) continue; float e = MathF.Max(y, _at[j].y); if (_hold.Blocked(P(i, e - y + 900), P(j, e - _at[j].y + 900), 1) || _hold.Blocked(P(i, e - y + 400), P(j, e - _at[j].y + 400), 1)) continue; to[k] = j; break; } }
            _to.Add(to);
        }
        for (int i = 0; i < _at.Count; i++) for (int k = 0; k < 4; k++) if (_to[i][k] is >= 0 and var j && _to[j][k ^ 1] != i) _to[i][k] = -1;
        // small islands, such as the top of a crate, belong to the floor round them
        _sheet = new int[_at.Count]; Array.Fill(_sheet, -1); var seen = new bool[_at.Count]; int sheets = 0;
        for (int i = 0; i < _at.Count; i++)
        {
            if (seen[i]) continue; var isle = new List<int> { i }; seen[i] = true; for (int h = 0; h < isle.Count; h++) foreach (int j in _to[isle[h]]) if (j >= 0 && !seen[j]) { seen[j] = true; isle.Add(j); }
            if (isle.Count < 64) continue;
            // one sheet has one height at each place
            foreach (int a in isle) { if (_sheet[a] >= 0) continue; var q = new Queue<int>(); int s = sheets++; void Put(int c) { if (_sheet[c] < 0 && _cell.TryAdd((s, _at[c].x, _at[c].z), c)) { _sheet[c] = s; q.Enqueue(c); } } Put(a); while (q.TryDequeue(out int c)) foreach (int j in _to[c]) if (j >= 0) Put(j); }
        }
        if (_cell.Count == 0) throw new MapError("there is not enough ground that players can walk on");
        for (int least = 4; ; least *= 2) { Pieces.Clear(); Doors.Clear(); _tree.Clear(); Tile(stop); Thin(least); Root(rooms ?? []); Renumber(); Open(stop); Link(rooms ?? [], start); if (least > 200 || Pieces.Count <= Limit && _tree.Count < Most && Doors.Count < Most) break; }
        Islands();
    }

    // ------------------------------------------------ rooms below the map
    // The game follows the way from the player to a man it calls and puts him on it, 24 m away and out of sight. Each room has a
    // second one behind it, whose two openings lie far apart on the map: a player beside the first one is called on from the other.
    void Root(IReadOnlyList<Vector3> rooms)
    {
        var all = Enumerable.Range(0, Pieces.Count).ToList(); if (rooms.Count == 0) { Split(all, 0); return; } _tree.Add(default); int map = Split(all, 0), back = -1;
        for (int i = rooms.Count - 1; i >= 0; i--)
        {
            int x = (int)MathF.Round(rooms[i].X / Step), z = (int)MathF.Round(rooms[i].Z / Step); foreach (float down in new[] { 0f, 3000f }) { Pieces.Add(new() { X0 = x - 2, X1 = x + 2, Z0 = z - 2, Z1 = z + 2, Sheet = -1 - i, Lo = rooms[i].Y - down, Hi = rooms[i].Y - down, Room = true, Node = _tree.Count }); _tree.Add(new() { Piece = Pieces.Count - 1, Front = -1 }); }
            _tree.Add(new() { N = Vector3.UnitY, D = rooms[i].Y - 1500, Front = _tree.Count - 2, Back = _tree.Count - 1, Piece = -1 }); int one = _tree.Count - 1;
            if (back < 0) back = one; else { _tree.Add(new() { N = Vector3.UnitX, D = (rooms[i].X + rooms[i + 1].X) / 2, Front = back, Back = one, Piece = -1 }); back = _tree.Count - 1; }
        }
        // the plane between the rooms and the map, where there is most space
        var (ma, mb) = Box(all); var ra = rooms.Aggregate(Vector3.Min) - new Vector3(1000, 3500, 1000); var rb = rooms.Aggregate(Vector3.Max) + new Vector3(1000, 2500, 1000); (float gap, Vector3 n, float at, bool over) cut = (float.MinValue, Vector3.UnitY, 0, true);
        for (int k = 0; k < 3; k++) { var n = k == 0 ? Vector3.UnitX : k == 1 ? Vector3.UnitY : Vector3.UnitZ; if (ma[k] - rb[k] > cut.gap) cut = (ma[k] - rb[k], n, (ma[k] + rb[k]) / 2, true); if (ra[k] - mb[k] > cut.gap) cut = (ra[k] - mb[k], n, (ra[k] + mb[k]) / 2, false); }
        _tree[0] = new() { N = cut.n, D = cut.at, Front = cut.over ? map : back, Back = cut.over ? back : map, Piece = -1 };
    }
    void Link(IReadOnlyList<Vector3> rooms, Vector3? start)
    {
        if (rooms.Count == 0) return; Islands(); int main = start is { } s && Pieces[Find(s + new Vector3(0, 800, 0))] is { Room: false } p0 ? Island[Pieces.IndexOf(p0)] : Island.Zip(Pieces).Where(t => !t.Second.Room).GroupBy(t => t.First).MaxBy(g => g.Sum(t => t.Second.Area))!.Key;
        // the ends of the floor: the place farthest from the start, and from there again
        var open = Pieces.Where((p, i) => Island[i] == main && !p.Room && p.X1 - p.X0 >= 4 && p.Z1 - p.Z0 >= 4).DefaultIfEmpty(Pieces.Where((p, i) => Island[i] == main && !p.Room).MaxBy(p => p.Area)!).Select(p => p.Middle with { Y = p.Lo }).ToList(); var from = start ?? open[0]; var ends = new List<Vector3> { open.MaxBy(p => Vector3.DistanceSquared(p, from)) }; for (int i = 0; i < 3; i++) ends.Add(open.MaxBy(p => ends.Min(e => Vector3.DistanceSquared(p, e))));
        for (int i = 0; i < rooms.Count; i++) { var to = ends[i % ends.Count]; int a = Find(rooms[i]), b = Find(rooms[i] - new Vector3(0, 3000, 0)), c = Find(to + new Vector3(0, 800, 0)); Open(a, b, ends.MaxBy(e => Vector3.DistanceSquared(e, to)) + new Vector3(0, 800, 0)); Open(b, c, to + new Vector3(0, 800, 0)); }
        void Open(int a, int b, Vector3 at) { int i = Doors.Count; Doors.Add(new() { A = a, B = b, At = new(at.X, Pieces[Find(at)].Lo, at.Z), N = Vector3.UnitZ, Half = 500, Height = 2500 }); Pieces[a].Doors.Insert(0, i); Pieces[b].Doors.Insert(0, i); }
    }

    // ------------------------------------------------ rectangles
    void Tile(CancellationToken stop)
    {
        var free = new HashSet<int>(_cell.Values); foreach (var g in _cell.GroupBy(c => c.Key.s).ToList())
        {
            int x0 = g.Min(c => c.Key.x), x1 = g.Max(c => c.Key.x), z0 = g.Min(c => c.Key.z), z1 = g.Max(c => c.Key.z), w = x1 - x0 + 1, s = g.Key; var map = new int[w, z1 - z0 + 1]; for (int i = 0; i < w; i++) for (int j = 0; j <= z1 - z0; j++) map[i, j] = -1; foreach (var c in g) map[c.Key.x - x0, c.Key.z - z0] = c.Value;
            while (true)
            {
                stop.ThrowIfCancellationRequested(); var found = new List<(int area, int x0, int x1, int z0, int z1)>(); var up = new int[w]; var side = new int[w];
                for (int z = 0; z <= z1 - z0; z++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        int c = map[x, z]; if (c < 0) { up[x] = side[x] = 0; continue; }
                        up[x] = z > 0 && map[x, z - 1] is >= 0 and var u && _to[c][3] == u ? up[x] + 1 : 1; side[x] = x > 0 && map[x - 1, z] is >= 0 and var l && _to[c][1] == l ? side[x] + 1 : 0;
                    }
                    (int area, int x0, int x1, int z0, int z1) best = default;
                    for (int r = 0; r < w; r++) { int h = up[r], a = r; while (h > 0) { int area = h * (r - a + 1); if (area > best.area) best = (area, a, r, z - h + 1, z); if (a == 0 || side[a] == 0) break; h = Math.Min(Math.Min(h, side[a]), up[--a]); if (h * (r + 1) <= best.area) break; } }
                    if (best.area > 0) found.Add(best);
                }
                if (found.Count == 0) break; int top = found.Max(f => f.area);
                foreach (var f in found.OrderByDescending(f => f.area))
                {
                    if (f.area < top * .6) break; bool whole = true; for (int x = f.x0; x <= f.x1 && whole; x++) for (int z = f.z0; z <= f.z1; z++) if (map[x, z] < 0) { whole = false; break; } if (!whole) continue;
                    var p = new Piece { X0 = f.x0 + x0, X1 = f.x1 + x0, Z0 = f.z0 + z0, Z1 = f.z1 + z0, Sheet = s }; for (int x = f.x0; x <= f.x1; x++) for (int z = f.z0; z <= f.z1; z++) map[x, z] = -1; Measure(p); Pieces.Add(p);
                }
            }
        }
    }
    /// <summary>Takes out pieces under this size, but not those that link one part of the floor with another.</summary>
    void Thin(int least)
    {
        var of = new Dictionary<int, int>(); for (int i = 0; i < Pieces.Count; i++) { var p = Pieces[i]; for (int x = p.X0; x <= p.X1; x++) for (int z = p.Z0; z <= p.Z1; z++) of[_cell[(p.Sheet, x, z)]] = i; }
        var next = new HashSet<int>[Pieces.Count]; for (int i = 0; i < next.Length; i++) next[i] = []; foreach (var (c, i) in of) foreach (int j in _to[c]) if (j >= 0 && of.TryGetValue(j, out int o) && o != i) { next[i].Add(o); next[o].Add(i); }
        var keep = Pieces.ConvertAll(p => p.Area >= least); var isle = new int[Pieces.Count];
        while (true)
        {
            Array.Fill(isle, -1); int n = 0; var size = new List<int>(); for (int i = 0; i < isle.Length; i++) { if (!keep[i] || isle[i] >= 0) continue; var s = new Stack<int>(); s.Push(i); isle[i] = n; size.Add(0); while (s.TryPop(out int c)) { size[n] += Pieces[c].Area; foreach (int o in next[c]) if (keep[o] && isle[o] < 0) { isle[o] = n; s.Push(o); } } n++; }
            bool more = false;
            foreach (int a in Enumerable.Range(0, n).OrderByDescending(a => size[a]))
            {
                var from = new int[isle.Length]; Array.Fill(from, -2); var q = new Queue<int>(); for (int i = 0; i < isle.Length; i++) if (isle[i] == a) { from[i] = -1; q.Enqueue(i); }
                while (q.TryDequeue(out int c)) foreach (int o in next[c].Order()) { if (from[o] != -2) continue; from[o] = c; if (!keep[o]) { q.Enqueue(o); continue; } if (isle[o] == a || size[isle[o]] < 16) continue; for (int b = o; b >= 0; b = from[b]) keep[b] = true; more = true; q.Clear(); break; }
                if (more) break;
            }
            if (!more) break;
        }
        var l = Pieces.Where((_, i) => keep[i]).ToList(); Pieces.Clear(); Pieces.AddRange(l);
    }
    void Measure(Piece p) { p.Lo = float.MaxValue; p.Hi = float.MinValue; for (int x = p.X0; x <= p.X1; x++) for (int z = p.Z0; z <= p.Z1; z++) { float y = _at[_cell[(p.Sheet, x, z)]].y; p.Lo = MathF.Min(p.Lo, y); p.Hi = MathF.Max(p.Hi, y); } }

    // ------------------------------------------------ tree of planes: every place in the room leads to a piece
    int Split(List<int> l, int deep)
    {
        int me = _tree.Count; _tree.Add(default); if (l.Count == 1) { _tree[me] = new() { Piece = l[0], Front = -1 }; Pieces[l[0]].Node = me; return me; }
        // upright planes between rectangles first: as few cuts and as even as possible
        (double cost, bool x, int at) best = (double.MaxValue, false, 0);
        for (int ax = 0; ax < 2; ax++)
        {
            (int a, int b) R(int i) => ax == 0 ? (Pieces[i].X0, Pieces[i].X1) : (Pieces[i].Z0, Pieces[i].Z1);
            foreach (int at in l.SelectMany(i => new[] { R(i).a, R(i).b + 1 }).Distinct()) { int lo = 0, hi = 0, cut = 0; foreach (int i in l) { var (a, b) = R(i); if (b < at) lo++; else if (a >= at) hi++; else cut++; } if (lo + cut == 0 || hi + cut == 0 || lo == 0 && hi == 0) continue; double c = 3.0 * cut + Math.Abs(lo - hi) * .5 + (lo == 0 || hi == 0 ? l.Count : 0); if (c < best.cost) best = (c, ax == 0, at); }
        }
        // a level plane where one floor lies over the other
        var down = l.OrderBy(i => Pieces[i].Lo).ToList(); float roof = float.MinValue; (double cost, float y, int n) level = (double.MaxValue, 0, 0); for (int k = 0; k + 1 < down.Count; k++) { roof = MathF.Max(roof, Pieces[down[k]].Hi); float next = Pieces[down[k + 1]].Lo; if (next - roof > 1000) { double c = Math.Abs(l.Count - 2 * (k + 1)) * .5; if (c < level.cost) level = (c, next - roof > 1500 ? next - 300 : (next + roof) / 2 + 200, k + 1); } }
        if (level.n > 0 && level.cost <= best.cost || best.cost == double.MaxValue && level.n > 0) { int a = Split(down.Skip(level.n).ToList(), deep + 1), b = Split(down.Take(level.n).ToList(), deep + 1); _tree[me] = new() { N = Vector3.UnitY, D = level.y, Front = a, Back = b, Piece = -1 }; return me; }
        if (best.cost == double.MaxValue || deep > 200)
        {
            // ramps that cross in height: cut the longest one
            int i = l.MaxBy(i => Pieces[i].Area); var p = Pieces[i]; if (p.Area == 1 || deep > 200) { var keep = l.MaxBy(i => Pieces[i].Area); foreach (int o in l) if (o != keep) Pieces[o].Node = -2; _tree[me] = new() { Piece = keep, Front = -1 }; Pieces[keep].Node = me; return me; }
            best = p.X1 - p.X0 >= p.Z1 - p.Z0 ? (0, true, (p.X0 + p.X1 + 1) / 2) : (0, false, (p.Z0 + p.Z1 + 1) / 2);
        }
        var f = new List<int>(); var g = new List<int>(); foreach (int i in l)
        {
            var p = Pieces[i]; int a = best.x ? p.X0 : p.Z0, b = best.x ? p.X1 : p.Z1; if (a >= best.at) f.Add(i); else if (b < best.at) g.Add(i);
            else { var q = new Piece { X0 = p.X0, X1 = p.X1, Z0 = p.Z0, Z1 = p.Z1, Sheet = p.Sheet }; if (best.x) { q.X0 = best.at; p.X1 = best.at - 1; } else { q.Z0 = best.at; p.Z1 = best.at - 1; } Measure(p); Measure(q); g.Add(i); f.Add(Pieces.Count); Pieces.Add(q); }
        }
        int fr = Split(f, deep + 1), ba = Split(g, deep + 1); _tree[me] = new() { N = best.x ? Vector3.UnitX : Vector3.UnitZ, D = best.at * Step - Step / 2, Front = fr, Back = ba, Piece = -1 }; return me;
    }
    /// <summary>Pieces in the order of the tree.</summary>
    void Renumber() { var keep = Pieces.Where(p => p.Node >= 0).OrderBy(p => p.Node).ToList(); Pieces.Clear(); Pieces.AddRange(keep); for (int i = 0; i < keep.Count; i++) { var c = _tree[keep[i].Node]; c.Piece = i; _tree[keep[i].Node] = c; } }
    /// <summary>The piece a place belongs to, in the way the game finds it.</summary>
    public int Find(Vector3 p) { int i = 0; while (_tree[i].Front >= 0) i = Vector3.Dot(_tree[i].N, p) >= _tree[i].D ? _tree[i].Front : _tree[i].Back; return _tree[i].Piece; }

    // ------------------------------------------------ openings and walls
    void Open(CancellationToken stop)
    {
        var owner = new Dictionary<int, int>(); for (int i = 0; i < Pieces.Count; i++) { var p = Pieces[i]; if (p.Room) continue; for (int x = p.X0; x <= p.X1; x++) for (int z = p.Z0; z <= p.Z1; z++) owner[_cell[(p.Sheet, x, z)]] = i; } var walls = new List<Door>();
        for (int i = 0; i < Pieces.Count; i++)
        {
            stop.ThrowIfCancellationRequested(); var p = Pieces[i]; if (p.Room) continue;
            for (int k = 0; k < 4; k++)
            {
                bool ax = k < 2; var n = new Vector3(k == 0 ? 1 : k == 1 ? -1 : 0, 0, k == 2 ? 1 : k == 3 ? -1 : 0); var u = ax ? Vector3.UnitZ : Vector3.UnitX; int from = ax ? p.Z0 : p.X0, to = ax ? p.Z1 : p.X1, edge = k switch { 0 => p.X1, 1 => p.X0, 2 => p.Z1, _ => p.Z0 };
                int Cell(int t) => _cell[ax ? (p.Sheet, edge, t) : (p.Sheet, t, edge)]; int Over(int t) { int j = _to[Cell(t)][k]; return j < 0 ? -1 : owner.TryGetValue(j, out int o) ? o : -2; }
                Vector3 C(int t, float up = 0) { var c = _at[Cell(t)]; return new(c.x * Step + 1.3f, c.y + up, c.z * Step + .7f); }
                for (int t = from; t <= to;)
                {
                    int o = Over(t), e = t; while (e < to && Over(e + 1) == o) e++; int a = t; t = e + 1; if (o == i || o >= 0 && o < i) continue; if (o == -1) { Walls(a, e); continue; } if (o < 0) continue;
                    // the body keeps its distance from what stands beside the opening
                    float End(int c, float s) { var q = C(c); float free = 2000; foreach (float up in new[] { 400f, 900f }) foreach (float off in new[] { 30f, Step - 30 }) if (_hold.Cast(q + n * off + new Vector3(0, up, 0), u * s, 2000, out float h, out _)) free = MathF.Min(free, h); int nc = _to[Cell(c)][ax ? (s > 0 ? 2 : 3) : (s > 0 ? 0 : 1)]; if (nc < 0) free = MathF.Min(free, Step / 2 + 150); float half = Step / 2; return free > Body + half ? half : free - Body; }
                    float ca = Vector3.Dot(C(a), u) - End(a, -1), cb = Vector3.Dot(C(e), u) + End(e, 1); float wide = (e - a + 1) * Step; if (cb - ca < 40) { if (wide < 750 && Tight(a, e)) { Walls(a, e); continue; } ca = cb = (ca + cb) / 2; }
                    // walls that stand askew: both ends move in until the body fits
                    var line = n * (Vector3.Dot(C(a), n) + Step / 2); float Free(float w) { int c = Math.Clamp((int)MathF.Round((w - Vector3.Dot(C(a), u)) / Step) + a, a, e); var q = line + u * w; q.Y = MathF.Max(_at[Cell(c)].y, _at[_to[Cell(c)][k]].y); float l = Body; foreach (float up in new[] { 400f, 900f }) for (int r = 0; r < 16; r++) if (_hold.Cast(q + new Vector3(0, up, 0), Item.Way(r * 22.5).F, l, out float h, out _)) l = h; return l; }
                    float l0 = ca, l1 = cb; while (l0 < l1 && Free(l0) < Fits) l0 += 50; while (l1 > l0 && Free(l1) < Fits) l1 -= 50; if (l0 < l1) { ca = l0; cb = l1; } else { float w0 = Vector3.Dot(C(a), u) - 100, w1 = Vector3.Dot(C(e), u) + 100, best = -1, m = w0; for (float w = w0; w <= w1; w += 25) { float l = Free(w) - MathF.Abs(w - (w0 + w1) / 2) * .01f; if (l > best) { best = l; m = w; } } ca = m - 20; cb = m + 20; }
                    float y = float.MaxValue; for (int c = a; c <= e; c++) y = MathF.Min(y, MathF.Min(_at[Cell(c)].y, _at[_to[Cell(c)][k]].y)); var at = n * (Vector3.Dot(C(a), n) + Step / 2) + u * ((ca + cb) / 2); at.Y = y; Doors.Add(new() { A = i, B = o, At = at, N = -n, Half = (cb - ca) / 2, Height = Room(at) });
                    bool Tight(int a2, int b2) { var q = C((a2 + b2) / 2) + n * (Step / 2) + new Vector3(0, 700, 0); return _hold.Cast(q, u, 2000, out float l1, out _) & _hold.Cast(q, -u, 2000, out float l2, out _) && l1 + l2 < 850; }
                }
                void Walls(int a, int e)
                {
                    float last = -1; int first = a; float Far(int t) { float l = 2000; foreach (float up in new[] { 500f, 1100f }) { if (!_hold.Cast(C(t, up), n, 700, out float h, out int tri) || MathF.Abs(_hold.N[tri].Y) > .3f) return -1; l = MathF.Min(l, h); } return l; }
                    for (int t = a; t <= e + 1; t++) { float f = t <= e ? Far(t) : -2; if (MathF.Abs(f - last) < 25) continue; if (last >= 0 && t - first >= 2) Wall(first, t - 1, last); first = t; last = f; }
                }
                void Wall(int a, int e, float far) { var m = (C(a) + C(e)) / 2; m.Y = MathF.Min(C(a).Y, C(e).Y); m += n * far; walls.Add(new() { A = i, At = m, N = -n, Half = (e - a + 1) * Step / 2, Height = Room(m - n * 60) }); }
            }
        }
        // walls are only there to lean on: the long ones first, as many as fit
        foreach (var w in walls.OrderByDescending(w => w.Half).Take(Math.Max(0, Math.Min(Most - 10 - Doors.Count, Pieces.Count * 5 / 2)))) Doors.Add(w);
        for (int i = 0; i < Doors.Count; i++) { Pieces[Doors[i].A].Doors.Add(i); if (Doors[i].B >= 0) Pieces[Doors[i].B].Doors.Add(i); }
        foreach (var p in Pieces) if (p.Doors.Count > 250) p.Doors.RemoveRange(250, p.Doors.Count - 250);
    }
    float Room(Vector3 at) => _hold.Cast(at + new Vector3(0, 200, 0), Vector3.UnitY, 20000, out float t, out _) ? MathF.Max(1500, t + 200) : 20000;

    void Islands()
    {
        Island = new int[Pieces.Count]; Array.Fill(Island, -1); int n = 0; for (int i = 0; i < Pieces.Count; i++) { if (Island[i] >= 0) continue; var q = new Stack<int>(); q.Push(i); Island[i] = n; while (q.TryPop(out int c)) foreach (int d in Pieces[c].Doors) if (Doors[d].B >= 0) { int o = Doors[d].A == c ? Doors[d].B : Doors[d].A; if (Island[o] < 0) { Island[o] = n; q.Push(o); } } n++; }
    }

    // ------------------------------------------------ all ways
    /// <summary>For each piece the way to every other: its length from opening to opening, and the opening to take.</summary>
    (float[] far, byte[] door) Ways(int from)
    {
        var far = new float[Pieces.Count]; Array.Fill(far, float.MaxValue); var door = new byte[Pieces.Count]; Array.Fill(door, (byte)255); far[from] = 0; var cost = new float[Doors.Count]; Array.Fill(cost, float.MaxValue); var first = new byte[Doors.Count]; var q = new PriorityQueue<(int door, int into), float>();
        for (int k = 0; k < Pieces[from].Doors.Count; k++) { int d = Pieces[from].Doors[k]; if (Doors[d].B < 0) continue; cost[d] = 0; first[d] = (byte)k; q.Enqueue((d, Doors[d].A == from ? Doors[d].B : Doors[d].A), 0); }
        while (q.TryDequeue(out var c, out float l))
        {
            if (l > cost[c.door]) continue; if (c.into != from && l < far[c.into]) { far[c.into] = l; door[c.into] = first[c.door]; }
            foreach (int d in Pieces[c.into].Doors) { if (d == c.door || Doors[d].B < 0) continue; float m = l + Vector3.Distance(Doors[d].At, Doors[c.door].At); if (m < cost[d]) { cost[d] = m; first[d] = first[c.door]; q.Enqueue((d, Doors[d].A == c.into ? Doors[d].B : Doors[d].A), m); } }
        }
        return (far, door);
    }

    /// <summary>The file with the ways. id: the number in the head of the stock file.</summary>
    public byte[] Nav(ushort id)
    {
        int n = Pieces.Count, pairs = n * (n - 1) / 2; var ways = new (float[] far, byte[] door)[n]; Parallel.For(0, n, i => ways[i] = Ways(i)); float longest = 1; foreach (var w in ways) foreach (float f in w.far) if (f < float.MaxValue) longest = MathF.Max(longest, f); int unit = Math.Max(1, (int)MathF.Ceiling(longest / 65000));
        var spots = new List<(Vector3 at, int door)>(); for (int i = 0; i < Doors.Count; i++) if (Doors[i] is { B: < 0, Half: >= 250 } d) { var at = d.At + d.N * 500 + new Vector3(0, 250, 0); if (Find(at) == d.A) spots.Add((at, i)); }
        int nodes = 0x38, words = nodes + 24 * _tree.Count, lists = words + 4 * n, doors = lists + Pieces.Sum(p => (2 * p.Doors.Count + 3) & ~3), marks = doors + 40 * Doors.Count, marked = marks + 20 * spots.Count, head = marked + 4 * spots.Count, order = head + 28, far = (order + 2 * n + 3) & ~3, kind = (far + 2 * pairs + 3) & ~3, go = (kind + pairs + 3) & ~3, back = (go + pairs + 3) & ~3, size = (back + pairs + 3) & ~3;
        var b = new byte[(size + 15) & ~15]; void U2(int o, int v) => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(o), (ushort)v); void U4(int o, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(o), v); void F4(int o, float v) => BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(o), v); void V(int o, Vector3 v) { F4(o, v.X); F4(o + 4, v.Y); F4(o + 8, v.Z); }
        U2(0, 0x200); U2(2, id); U2(4, 1); U4(8, 0x14); U4(12, size); U4(16, size); int h = 0x14; U2(h, _tree.Count); U2(h + 2, Doors.Count); U2(h + 4, spots.Count); U2(h + 10, 1); U4(h + 12, nodes); U4(h + 16, doors); U4(h + 20, marks); U4(h + 24, head); U4(h + 28, head); U4(h + 32, size);
        int list = lists; for (int i = 0; i < _tree.Count; i++)
        {
            int o = nodes + 24 * i; var c = _tree[i]; if (c.Front >= 0) { U2(o, c.Front); U2(o + 2, c.Back); V(o + 8, c.N); F4(o + 20, c.D); continue; }
            var p = Pieces[c.Piece]; U4(o, -1); U4(o + 4, 3); U2(o + 8, p.Doors.Count); U4(o + 12, list); U4(o + 16, words + 4 * c.Piece); U2(words + 4 * c.Piece, c.Piece); for (int k = 0; k < p.Doors.Count; k++) U2(list + 2 * k, p.Doors[k]); list += (2 * p.Doors.Count + 3) & ~3; U2(order + 2 * c.Piece, i);
        }
        for (int i = 0; i < Doors.Count; i++) { int o = doors + 40 * i; var d = Doors[i]; U2(o, Pieces[d.A].Node); U2(o + 2, d.B < 0 ? 0xFFFF : Pieces[d.B].Node); V(o + 4, d.At); F4(o + 16, d.Half); F4(o + 20, d.Height); V(o + 24, d.N); U4(o + 36, d.B < 0 ? 1 : 0); }
        for (int i = 0; i < spots.Count; i++) { int o = marks + 20 * i; V(o, spots[i].at); U2(o + 12, 1); U4(o + 16, marked + 4 * i); U2(marked + 4 * i, spots[i].door); }
        U2(head, n); U2(head + 4, unit); U4(head + 8, order); U4(head + 12, far); U4(head + 16, kind); U4(head + 20, go); U4(head + 24, back);
        for (int i = 0, t = 0; i < n; i++) for (int j = i + 1; j < n; j++, t++) { float f = ways[i].far[j]; if (f == float.MaxValue) { U2(far + 2 * t, 0xFFFF); b[go + t] = b[back + t] = 255; continue; } U2(far + 2 * t, Math.Clamp((int)MathF.Round(f / unit), 1, 65534)); b[go + t] = ways[i].door[j]; b[back + t] = ways[j].door[i]; }
        return b;
    }

    // ------------------------------------------------ search areas
    public sealed record Area(Vector3 Middle, Vector3 Half, List<int> Pieces);
    /// <summary>The floor in n areas of about the same size.</summary>
    public List<Area> Areas(int n)
    {
        int main = Island.Zip(Pieces).GroupBy(t => t.First).MaxBy(g => g.Sum(t => t.Second.Area))!.Key; var l = new List<List<int>> { Enumerable.Range(0, Pieces.Count).Where(i => Island[i] == main && !Pieces[i].Room).ToList() }; int Size(List<int> p) => p.Sum(i => Pieces[i].Area);
        while (l.Count < n)
        {
            var p = l.Where(x => x.Count > 1).DefaultIfEmpty().MaxBy(x => x == null ? 0 : Size(x)); if (p == null) { l.Add([.. l[l.Count % Math.Max(1, l.Count)]]); continue; }
            var (a, b) = Box(p); bool x = b.X - a.X >= b.Z - a.Z; var s = p.OrderBy(i => x ? Pieces[i].Middle.X : Pieces[i].Middle.Z).ToList(); int half = Size(p) / 2, sum = 0, k = 0; while (k < s.Count - 1 && (k == 0 || sum + Pieces[s[k]].Area / 2 < half)) sum += Pieces[s[k++]].Area; l.Remove(p); l.Add(s[..k]); l.Add(s[k..]);
        }
        return l.ConvertAll(p => { var (a, b) = Box(p); return new Area((a + b) / 2, (b - a) / 2, p); });
    }
    (Vector3 a, Vector3 b) Box(List<int> p) { var a = new Vector3(float.MaxValue); var b = new Vector3(float.MinValue); foreach (int i in p) { var q = Pieces[i]; a = Vector3.Min(a, new(q.X0 * Step - 375, q.Lo - 500, q.Z0 * Step - 375)); b = Vector3.Max(b, new(q.X1 * Step + 375, q.Hi + 2500, q.Z1 * Step + 375)); } return (a, b); }

    /// <summary>The file with the search areas: the sets of the stock file, each with as many areas as before.</summary>
    public (byte[] file, Dictionary<uint, List<Area>> sets) Zones(byte[] stock)
    {
        var r = new Bin(stock); int sets = r.I32(8), o = 0x10; var l = new List<(int no, uint name, int n)>(); for (int i = 0; i < sets; i++, o += 20) l.Add((r.I32(o), r.U32(o + 4), r.U16(o + 8))); var made = new Dictionary<uint, List<Area>>();
        int at = 0x10 + 20 * sets, size = at + l.Sum(s => 128 * s.n + 4 * (s.n * (s.n - 1) / 2)); var b = new byte[size]; void U2(int p, int v) => BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(p), (ushort)v); void U4(int p, int v) => BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(p), v); void V(int p, Vector3 v) { for (int k = 0; k < 3; k++) BinaryPrimitives.WriteSingleLittleEndian(b.AsSpan(p + 4 * k), v[k]); }
        U4(0, 100000); U4(4, size); U4(8, sets); U4(12, 0x10);
        for (int i = 0; i < sets; i++)
        {
            var (no, name, n) = l[i]; var a = Areas(n); made.TryAdd(name, a); int h = 0x10 + 20 * i, zones = at, list = at + 128 * n; U4(h, no); U4(h + 4, (int)name); U2(h + 8, n); U2(h + 10, n * (n - 1) / 2); U4(h + 12, list); U4(h + 16, zones); at = list + 4 * (n * (n - 1) / 2); int Far(int p, int q) => (int)Vector3.Distance(a[p].Middle, a[q].Middle);
            var set = a.ConvertAll(x => x.Pieces.ToHashSet()); bool Next(int p, int q) => p != q && a[p].Pieces.Any(c => Pieces[c].Doors.Any(d => Doors[d].B >= 0 && set[q].Contains(Doors[d].A == c ? Doors[d].B : Doors[d].A)));
            for (int p = 0; p < n; p++) { var near = Enumerable.Range(0, n).Where(q => Next(p, q)).OrderBy(q => Far(p, q)).Take(12).ToList(); int z = zones + 128 * p; U2(z, p); b[z + 3] = (byte)near.Count; for (int k = 0; k < near.Count; k++) { U4(z + 8 + 8 * k, near[k]); U4(z + 12 + 8 * k, Far(p, near[k])); } V(z + 104, a[p].Middle); V(z + 116, a[p].Half); }
            for (int p = 0, t = 0; p < n; p++) for (int q = p + 1; q < n; q++) U4(list + 4 * t++, Far(p, q));
        }
        return (b, made);
    }
}
