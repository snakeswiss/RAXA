// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>Where an original boss fights: the middle, how far he goes from it, on how many stops at most, on other floors too.</summary>
public sealed record Arena { public V3? Middle { get; init; } public double Radius { get; init; } = 16000; public int Stops { get; init; } = 60; public bool Floors { get; init; } }

/// <summary>The bosses of the boss rush on any map: their stage brings fight, voices and program, the map brings the ground.</summary>
public static class BossMake
{
    /// <summary>The boss of this stage, if it has one.</summary>
    public static ThingObj? Of(MapDoc d) => d.All<ThingObj>().FirstOrDefault(t => t.Kind == ThingKind.Boss);
    public static Arena ArenaOf(MapDoc d) => d.Mission?.Arena ?? Usual(Of(d)?.Info ?? "");
    public static Arena Usual(string boss) => boss switch { "Null" => new() { Radius = 24000, Stops = 100 }, "Gene" => new() { Radius = 10000, Stops = 2 }, "Metal Gear" => new() { Radius = 13000, Stops = 0 }, "Cunningham" => new() { Radius = 12000, Stops = 0 }, _ => new() };
    public static bool Walks(string boss) => boss is "Python" or "Null" or "Gene";

    /// <summary>Ground that can be walked on, in squares of 25 cm, with the room around each.</summary>
    sealed class Ground
    {
        const float S = 250; public readonly List<Vector3> All; readonly Dictionary<(int, int, int), int> _at = []; public readonly float[] Room;
        static (int x, int y, int z) K(Vector3 p) => ((int)MathF.Round(p.X / S), (int)MathF.Round(p.Y / S), (int)MathF.Round(p.Z / S));
        int At(int x, int y, int z) { for (int h = 0; h < 3; h++) { if (_at.TryGetValue((x, y + h, z), out int i)) return i; if (h > 0 && _at.TryGetValue((x, y - h, z), out i)) return i; } return -1; }
        public Ground(List<Vector3> reach, CancellationToken stop)
        {
            All = reach; for (int i = 0; i < reach.Count; i++) _at.TryAdd(K(reach[i]), i); Room = new float[reach.Count]; Array.Fill(Room, float.MaxValue); var q = new Queue<int>();
            for (int i = 0; i < reach.Count; i++) { var (x, y, z) = K(reach[i]); bool edge = false; for (int a = -1; a <= 1 && !edge; a++) for (int b = -1; b <= 1 && !edge; b++) edge = At(x + a, y, z + b) < 0; if (edge) { Room[i] = 0; q.Enqueue(i); } }
            while (q.Count > 0) { stop.ThrowIfCancellationRequested(); int i = q.Dequeue(); var (x, y, z) = K(reach[i]); for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { int j = At(x + a, y, z + b); float r = Room[i] + (a != 0 && b != 0 ? 354 : S); if (j >= 0 && Room[j] > r + 1) { Room[j] = r; q.Enqueue(j); } } }
        }
        /// <summary>The place with the most open ground around it.</summary>
        public int Best(double radius, bool open)
        {
            if (open) return Enumerable.Range(0, All.Count).MaxBy(i => Room[i]); int best = 0, most = -1; int step = Math.Max(1, All.Count / 400);
            for (int i = 0; i < All.Count; i += step) { if (Room[i] < 1000) continue; int n = 0; for (int k = 0; k < All.Count; k += 7) { var v = All[k] - All[i]; if (Math.Abs(v.Y) < 1500 && v.X * v.X + v.Z * v.Z < radius * radius) n += Room[k] >= 750 ? 2 : 1; } if (n > most) (most, best) = (n, i); }
            return best;
        }
        public int Nearest(Vector3 p, float room) { int best = -1; float d = float.MaxValue; for (int i = 0; i < All.Count; i++) { if (Room[i] < room) continue; float q = Vector3.DistanceSquared(All[i], p); if (q < d) (d, best) = (q, i); } return best >= 0 ? best : room > 0 ? Nearest(p, 0) : 0; }
    }

    static ColStop Stop(Vector3 p, Vector3 to, int act, int move, int time) { var v = V3.From(to - p); double w = Math.Atan2(v.X, v.Z); return new() { Pos = V3.From(p), Look = V3.From(p) + new V3(Math.Sin(w) * 10000, 0, Math.Cos(w) * 10000), Act = act, Move = move, Time = time, Turn = (short)Math.Round(w * 32768 / Math.PI) }; }

    /// <summary>Puts the boss, his way, the player and the things of the fight on the map. Used for a new map and whenever the arena changes.</summary>
    public static void Layout(MapDoc d, HashSet<uint> keep, CancellationToken stop = default)
    {
        var boss = Of(d) ?? throw new MapError("this stage has no boss"); var finder = new Finder(d, stop, true); if (finder.Reach.Count < 200) throw new MapError("there is not enough ground that players can walk on");
        var a = ArenaOf(d); var g = new Ground(finder.Reach, stop); bool open = boss.Info is "Metal Gear"; int mid = a.Middle is { } want ? g.Nearest(want.F, open ? 4000 : 750) : g.Best(a.Radius, open); var at = g.All[mid]; double R = a.Radius;
        bool In(Vector3 p, double r) { var v = p - at; return (a.Floors || Math.Abs(v.Y) < 1500) && v.X * v.X + v.Z * v.Z <= r * r; }
        // the player: a little away from the middle, where he can see it
        var hold = Solid.Of(d.All<ColObj>().Where(c => c.From >= 0).SelectMany(c => c.Faces), Surface.Holds); float away = boss.Info switch { "Metal Gear" => (float)Math.Min(22000, Math.Max(R, g.Room[mid] * 1.6f)), "Gene" => 5000, "Cunningham" => 9000, _ => 10000 };
        bool Sees(Vector3 p) { var v = at - p; float l = v.Length(); return l < 1 || !hold.Cast(p + new Vector3(0, 1400, 0), v / l, l, out _, out _); }
        int start = -1; float off = float.MaxValue; for (int i = 0; i < g.All.Count; i++) { if (g.Room[i] < 750 || !In(g.All[i], away + 6000)) continue; float q = Math.Abs(Vector3.Distance(g.All[i], at) - away); if (q < off && Sees(g.All[i])) (off, start) = (q, i); } if (start < 0) start = g.Nearest(at + new Vector3(0, 0, away), 500);
        var from = g.All[start]; double Way(Vector3 p, Vector3 to) => Item.Wrap(Math.Atan2(to.X - p.X, to.Z - p.Z) * 180 / Math.PI);
        // everything else of the stage stays round the fight
        var near = g.All.Where((p, i) => g.Room[i] >= 500 && In(p, R * 1.2)).ToList(); if (near.Count < 20) near = g.All.Where(p => In(p, R * 2)).DefaultIfEmpty(at).ToList(); var spots = SoloMake.Spread(near, 48, from); int s = 0; var boxes = d.Base != null ? PathNet.Boxes(d.Base) : []; var round = SoloMake.Spread(near.Where(p => Vector3.Distance(p, from) is > 1500 and < 8000).DefaultIfEmpty(from).ToList(), Math.Max(1, boxes.Count), from);
        foreach (var p in d.All<PlaceObj>().Where(p => !keep.Contains(p.P.Name)).ToList()) { var q = d.Own<PlaceObj>(p.Id)!; int b = boxes.IndexOf(p.P.Name); q.P.Pos = b >= 0 ? V3.From(round[b % round.Count]) + new V3(0, 1000, 0) : V3.From(spots[s++ % spots.Count]); if (q.P.Yaw != null) q.Yaw = Way(q.P.Pos.F, at); }
        foreach (var t in d.All<ThingObj>().Where(t => t.Free && t.Seat == 0 && t.Kind != ThingKind.Boss).ToList()) { var q = d.Own<ThingObj>(t.Id)!; q.Pos = V3.From(t.Kind == ThingKind.Start ? from : spots[s++ % spots.Count]); if (t.Kind == ThingKind.Start) q.Yaw = Way(from, at); }
        foreach (var r in d.All<RouteObj>().Where(r => r.R.Name != boss.Round).ToList()) { var q = d.Own<RouteObj>(r.Id)!; var p = spots[s++ % spots.Count]; q.R.Stops = q.R.Stops.ConvertAll(x => x with { Pos = V3.From(p) + new V3(0, 250, 0), Look = V3.From(at) }); q.Hidden = true; }
        var o = d.Own<ThingObj>(boss.Id)!; var stand = at; if (boss.Info is "Python" or "Null" or "Gene") { int i = g.Nearest(at, 750); stand = g.All[i]; } o.Pos = V3.From(stand) + new V3(0, boss.Info == "Cunningham" ? 4000 : 1000, 0); o.Yaw = Way(stand, from);
        if (open) { double h = Math.Clamp(g.Room[mid] - 2500, 2500, R); o.Field = [at.X - h, at.Z - h, at.X + h, at.Z + h]; }
        if (Walks(boss.Info) && d.All<RouteObj>().FirstOrDefault(r => r.R.Name == boss.Round) is { } way) { var q = d.Own<RouteObj>(way.Id)!; q.R.Stops = Round(boss.Info, a, g, finder, at, stop); q.Name = Tr.T("Way of {0}", boss.Info); q.Hidden = false; }
        d.Mission = d.Mission! with { Arena = a with { Middle = V3.From(at) } }; d.Dirty |= Part.Places | Part.Script | Part.Collision;
    }

    /// <summary>A closed way round the arena, past everything that stands there, in straight lines that can be walked.</summary>
    static List<ColStop> Round(string boss, Arena a, Ground g, Finder finder, Vector3 at, CancellationToken stop)
    {
        var up = new Vector3(0, 250, 0); var all = Enumerable.Range(0, g.All.Count).Where(i => g.Room[i] >= 500 && (a.Floors || Math.Abs(g.All[i].Y - at.Y) < 1500)).Select(i => g.All[i]).Where(p => { var v = p - at; return v.X * v.X + v.Z * v.Z <= a.Radius * a.Radius; }).ToList(); if (all.Count == 0) all = [at];
        if (boss == "Gene") { var p = all.MaxBy(q => Math.Min(5000, Vector3.Distance(q, at))); var far = all.Where(q => Vector3.Distance(q, p) <= 11000).MaxBy(q => Vector3.Distance(q, p)); return [Stop(p + up, at, 0, 0, 0), Stop(far + up, at, 0, 0, 0)]; }
        // corners: in every direction the farthest ground, then what lies in between
        int n = boss == "Null" ? 16 : 12; var keys = new List<Vector3>(); for (int k = 0; k < n; k++) { double w = 2 * Math.PI * k / n; var dir = new Vector3((float)Math.Sin(w), 0, (float)Math.Cos(w)); var c = all.Where(p => { var v = p - at; v.Y = 0; float l = v.Length(); return l > 1500 && Vector3.Dot(v / l, dir) > .966f; }).ToList(); if (c.Count == 0) continue; var far = c.Max(p => Vector3.Distance(p, at)); float take = k % 2 == 0 ? .95f : .55f; keys.Add(c.MinBy(p => Math.Abs(Vector3.Distance(p, at) - far * take))); }
        if (keys.Count < 3) keys = SoloMake.Spread(all, 4, at); float Long(Vector3 p, Vector3 to) { if (finder.Way(p, to) is not { } w) return 1e6f; float n = 0; foreach (var q in w) { n += Vector3.Distance(p, q); p = q; } return n + Vector3.Distance(p, to); }
        // a corner that costs a long way there and back is left out, as long as enough stay
        for (bool more = true; more && keys.Count > 5;) { stop.ThrowIfCancellationRequested(); more = false; float worst = 6000; int drop = -1; for (int k = 0; k < keys.Count; k++) { var x = keys[(k + keys.Count - 1) % keys.Count]; var y = keys[(k + 1) % keys.Count]; float c = Long(x, keys[k]) + Long(keys[k], y) - Long(x, y); if (c > worst) (worst, drop) = (c, k); } if (drop >= 0) { keys.RemoveAt(drop); more = true; } }
        var l = new List<Vector3>();
        for (int k = 0; k < keys.Count; k++) { stop.ThrowIfCancellationRequested(); var p = keys[k]; var to = keys[(k + 1) % keys.Count]; if (l.Count > 0 && finder.Way(l[^1], p) == null) continue; if (l.Count == 0 || Vector3.Distance(l[^1], p) > 400) l.Add(p); if (finder.Way(p, to) is { } w) foreach (var q in w) if (Vector3.Distance(l[^1], q) > 400) l.Add(q); }
        while (l.Count > 2 && finder.Way(l[^1], l[0]) is null) l.RemoveAt(l.Count - 1); if (l.Count > 1 && Vector3.Distance(l[0], l[^1]) < 400) l.RemoveAt(l.Count - 1);
        int most = Math.Clamp(a.Stops, 4, 100); while (l.Count > most) { int drop = Enumerable.Range(0, l.Count).MinBy(i => { var x = l[(i + l.Count - 1) % l.Count]; var y = l[(i + 1) % l.Count]; return Vector3.Distance(x, l[i]) + Vector3.Distance(l[i], y) - Vector3.Distance(x, y); }); l.RemoveAt(drop); }
        // Null stands now and then, Python never does
        return l.Select((p, i) => boss == "Null" && i % 7 == 3 ? Stop(p + up, at, i % 2 == 0 ? 2 : 3, 1, 120) : Stop(p + up, at, 1, 1, 0)).ToList();
    }
}
