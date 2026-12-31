// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>A first layout of spawns and goals over the ground that players get to.</summary>
public static class PlacePlan
{
    public static List<(int id, V3 p, double? yaw)> Make(MapDoc d, CancellationToken stop = default)
    {
        var places = d.All<PlaceObj>().Where(p => PlaceNames.Find(p.P.Name, out _, out _)).ToList(); var reach = new Finder(d, stop).Reach; if (reach.Count < 200) { var m = d.Freeze(); var c = d.Bounds().Center; m.Items = [.. d.Items.Where(i => i is ColObj or LadderObj)]; foreach (var (x, z) in new[] { (0, 0), (3000, 0), (-3000, 0), (0, 3000), (0, -3000) }) m.Items.Add(new PlaceObj { Id = -1 - m.Items.Count, P = new ColPlace { Name = PlaceNames.Code(0, 1), Pos = new(c.X + x, d.Bounds().Hi.Y, c.Z + z) } }); reach = new Finder(m, stop).Reach; }
        if (reach.Count < 200) throw new MapError("there is not enough ground that players can walk on");
        var solid = Solid.Of(d.All<ColObj>().Where(c => c.From >= 0).SelectMany(c => c.Faces), Surface.Holds); var set = reach.Select(p => ((int)MathF.Round(p.X / 250), (int)MathF.Round(p.Y / 100), (int)MathF.Round(p.Z / 250))).ToHashSet();
        // open ground: every place round it is ground of the same height
        bool Open(Vector3 p) { int x = (int)MathF.Round(p.X / 250), y = (int)MathF.Round(p.Y / 100), z = (int)MathF.Round(p.Z / 250); for (int i = -2; i <= 2; i++) for (int j = -2; j <= 2; j++) { bool ok = false; for (int h = -1; h <= 1 && !ok; h++) ok = set.Contains((x + i, y + h, z + j)); if (!ok) return false; } return !solid.Blocked(p + Vector3.UnitY * 200, p + Vector3.UnitY * 1800); }
        var good = reach.Where(Open).ToList(); if (good.Count < 60) good = reach; var lo = good.Aggregate(Vector3.Min); var hi = good.Aggregate(Vector3.Max); bool alongX = hi.X - lo.X >= hi.Z - lo.Z; float A(Vector3 p) => alongX ? p.X : p.Z; var sorted = good.OrderBy(A).ToList(); var mid = good.Aggregate(Vector3.Zero, (a, b) => a + b) / good.Count;
        // far from each other: the next one is always the place with the greatest distance to the ones chosen
        List<Vector3> Spread(List<Vector3> from, int n, Vector3 first) { var o = new List<Vector3>(); if (from.Count == 0) from = good; var dist = new float[from.Count]; Array.Fill(dist, float.MaxValue); var cur = from.MinBy(p => Vector3.DistanceSquared(p, first)); for (int k = 0; k < n; k++) { o.Add(cur); int best = 0; for (int i = 0; i < from.Count; i++) { dist[i] = MathF.Min(dist[i], Vector3.DistanceSquared(from[i], cur)); if (dist[i] > dist[best]) best = i; } cur = from[best]; } return o; }
        var res = new List<(int, V3, double?)>(); double Look(Vector3 p, Vector3 at) => Item.Wrap(Math.Atan2(at.X - p.X, at.Z - p.Z) * 180 / Math.PI); void Put(int list, List<Vector3> at, bool turn) { var l = places.Where(p => PlaceNames.Find(p.P.Name, out int q, out _) && q == list).OrderBy(p => { PlaceNames.Find(p.P.Name, out _, out int k); return k; }).ToList(); for (int i = 0; i < l.Count && i < at.Count; i++) res.Add((l[i].Id, new V3(Math.Round(at[i].X), Math.Round(at[i].Y), Math.Round(at[i].Z)), turn ? Look(at[i], mid) : null)); }
        List<Vector3> Side(bool red, double share) { int n = Math.Max(8, (int)(sorted.Count * share)); return red ? sorted.Take(n).ToList() : sorted.Skip(sorted.Count - n).ToList(); } var endR = Side(true, .04); var endB = Side(false, .04); Vector3 Mid(List<Vector3> l) => l.MinBy(p => Vector3.DistanceSquared(p, l.Aggregate((a, b) => a + b) / l.Count));
        for (int l = 0; l < PlaceNames.Lists.Length; l++)
        {
            stop.ThrowIfCancellationRequested(); var (n, _, c, team) = PlaceNames.Lists[l]; switch (n)
            {
                case "DM": Put(l, Spread(good, c, Mid(endR)), true); break; case "CM_GOAL": Put(l, Spread(good, c, mid), false); break; case "TARGET": Put(l, Spread(good, c, mid), true); break; case "KEROTAN": Put(l, [good.MinBy(p => Vector3.DistanceSquared(p, mid))], false); break; case "GOAL_A": Put(l, [Mid(Side(true, .10))], false); break; case "GOAL_B": Put(l, [Mid(Side(false, .10))], false); break; case "CAMERA": break;
                default: { bool first = n.Contains('1'); var side = Side(team == 1, first ? .12 : .30); if (first) { var m = Mid(side); side = side.OrderBy(p => Vector3.DistanceSquared(p, m)).Take(Math.Max(120, side.Count / 3)).ToList(); } Put(l, Spread(side, c, Mid(side)), true); break; }
            }
        }
        return res;
    }
}

/// <summary>Half ball with a picture bent round it, seen from inside.</summary>
public static class SkyDome
{
    public static Soup Make(uint tex, double radius = 90000, int sides = 16, int rings = 5)
    {
        var s = new Soup(); Vector3 P(int i, int j) { double a = 2 * Math.PI * i / sides, b = Math.PI / 2 * j / rings; return new((float)(Math.Sin(a) * Math.Cos(b) * radius), (float)(Math.Sin(b) * radius * .6), (float)(Math.Cos(a) * Math.Cos(b) * radius)); } Vector2 U(int i, int j) => new(2f * i / sides, .98f - .96f * j / rings);
        for (int j = 0; j < rings; j++) for (int i = 0; i < sides; i++) foreach (var t3 in new[] { new[] { (i, j), (i + 1, j + 1), (i + 1, j) }, [(i, j), (i, j + 1), (i + 1, j + 1)] }) { if (j == rings - 1 && t3[1] == (i, j + 1)) continue; int t = s.Add(tex, Draw.Unlit, 0); for (int k = 0; k < 3; k++) { var (a, b) = t3[k]; var p = P(a, b); s.Corner(t, k, p, -Vector3.Normalize(p), U(a, b), 255, Vector3.One); } } s.Orient(); return s;
    }
}

/// <summary>A small map made by the program itself, to try everything on.</summary>
public static class Example
{
    public static MapDoc Make()
    {
        var d = StageIo.Empty("Example yard"); d.Begin("example"); uint T(string n) => Patterns.Use(d, n); int Snd(string n) => Math.Max(0, d.Sounds.IndexOf(Hash.Str24(n)));
        MeshObj Put(string name, ShapeSpec s, string pic, double x, double y, double z, double yaw = 0, int sound = 0, ColMode col = ColMode.Faces) { var m = d.Add(new MeshObj { Name = name, Mesh = (s with { Tex = T(pic) }).Make(), Pos = new((float)x, (float)y, (float)z), Rot = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (float)(yaw * Math.PI / 180)), Collide = col, Sound = sound }); return m; } ShapeSpec K(ShapeKind k, double w, double h, double dp) => ShapeSpec.Default(k) with { W = w, H = h, D = dp };
        Put("Ground", K(ShapeKind.Floor, 52000, 0, 40000) with { Tile = 4000 }, "asphalt", 0, 0, 0); Put("Lawn", K(ShapeKind.Box, 14000, 60, 9000) with { Tile = 3000 }, "grass", -17000, 0, 13500, 0, Snd("GRAS_A"));
        foreach (var (x, z, w, yaw) in new[] { (0.0, -20000.0, 52600.0, 0.0), (0, 20000, 52600, 0), (-26000, 0, 40000, 90), (26000, 0, 40000, 90) }) { Put("Wall", K(ShapeKind.Wall, w, 3400, 600), "brick", x, 0, z, yaw); Put("Coping", K(ShapeKind.Box, w + 200, 200, 800) with { Tile = 2000 }, "concrete", x, 3400, z, yaw, 0, ColMode.None); }
        // hall with doors, a gallery inside and a flat roof to walk on
        foreach (var (z, _) in new[] { (-14000.0, 0), (-4000.0, 1) }) { Put("Hall front", K(ShapeKind.Doorway, 9000, 4200, 400) with { T = 2400 }, "plaster", -13500, 0, z); Put("Hall front", K(ShapeKind.Doorway, 9000, 4200, 400) with { T = 2400 }, "plaster", -4500, 0, z); } foreach (double x in new[] { -18200.0, 200 }) Put("Hall side", K(ShapeKind.Wall, 10400, 4200, 400), "plaster", x, 0, -9000, 90); Put("Hall floor", K(ShapeKind.Box, 18000, 40, 9600) with { Tile = 2000 }, "tiles", -9000, 0, -9000); Put("Hall roof", K(ShapeKind.Box, 19400, 400, 11400) with { Tile = 3000 }, "concrete", -9000, 4200, -9000); foreach (double x in new[] { -14000.0, -9000, -4000 }) Put("Pillar", K(ShapeKind.Pillar, 700, 4200, 700), "concrete", x, 0, -9000);
        // platform with stairs, ramp, railing and a ladder
        Put("Platform", K(ShapeKind.Box, 12000, 4000, 8000) with { Tile = 2000 }, "metal", 15000, 0, -10000, 0, Snd("IRON_A")); Put("Stairs", K(ShapeKind.Stairs, 2600, 4000, 6000) with { N = 16 }, "concrete", 11500, 0, -3000, 0); Put("Bridge", K(ShapeKind.Box, 8600, 300, 2200), "grate", 4900, 3900, -10000, 0, Snd("IRON_B")); foreach (double z in new[] { -11050.0, -8950 }) Put("Railing", K(ShapeKind.Railing, 8000, 1000, 100), "hazard", 4900, 4200, z, 0, Snd("IRON_A")); Put("Railing", K(ShapeKind.Railing, 7800, 1000, 100), "hazard", 17000, 4000, -6060, 0, Snd("IRON_A")); Put("Railing", K(ShapeKind.Railing, 7800, 1000, 100), "hazard", 20940, 4000, -10000, 90, Snd("IRON_A"));
        // vent under a block, crates, fence
        foreach (double z in new[] { 6700.0, 9300 }) Put("Bunker side", K(ShapeKind.Wall, 7000, 700, 2000), "concrete", 9000, 0, z); Put("Bunker", K(ShapeKind.Box, 7000, 2100, 4600) with { Tile = 2000 }, "concrete", 9000, 700, 8000); foreach (var (x, y, z, yaw) in new[] { (-3000.0, 0.0, 4000.0, 10.0), (-1700, 0, 4100, 0), (-2400, 1200, 4050, 24), (-9000, 0, 7000, 45), (17000, 0, 2500, 0), (18300, 0, 2500, 0), (17000, 0, 3800, 12), (-21000, 0, -2000, 30), (21000, 0, 14000, 0), (19700, 0, 14100, 8) }) Put("Crate", K(ShapeKind.Box, 1200, 1200, 1200) with { Tile = 1200 }, "crate", x, y, z, yaw, Snd("WOOD_A"), ColMode.Box); foreach (double x in new[] { -21000.0, -15000 }) Put("Fence", K(ShapeKind.Fence, 6000, 2400, 0) with { Tile = 2000 }, "fence", x, 60, 9000); Put("Low wall", K(ShapeKind.Wall, 6000, 1100, 500), "brick", 0, 0, 13000); Put("Low wall", K(ShapeKind.Wall, 5000, 1100, 500), "brick", 17000, 0, 9000, 90); foreach (double x in new[] { -6000.0, 6000, 20000 }) { Put("Lamp post", K(ShapeKind.Pillar, 200, 5200, 200) with { N = 6 }, "metal", x, 0, 1000); Put("Lamp head", K(ShapeKind.Box, 900, 160, 400), "plaster", x, 5200, 1000, 0, 0, ColMode.None); }
        foreach (var m in d.All<MeshObj>().ToList()) if (m.Collide != ColMode.None) ColMake.Update(d, m);
        d.Add(new ZoneObj { Name = "Vent", Z = new ColZone { Id = 0x7AFC08, Center = new(9000, 300, 8000), Half = new(3600, 300, 400) } }); d.Add(new ZoneObj { Name = "Hall", Z = new ColZone { Id = 0x2826F3, Center = new(-9000, 2100, -9000), Half = new(9000, 2100, 4900) } }); d.Add(new ZoneObj { Name = "Under the map", Z = new ColZone { Id = 0x0B30A5, Center = new(0, -6000, 0), Half = new(40000, 2000, 34000) } });
        d.Add(new LadderObj { Name = "Ladder 1", Base = new(19000, 0, -14000), Height = 4000, Turn16 = 0, Key = 0x0165E832, FootZone = 0x018784, TopZone = 0x159B54, OnMap = true }); for (int i = 0; i < 9; i++) Put("Rung", K(ShapeKind.Box, 600, 50, 50), "metal", 19000, 200 + 450 * i, -14060, 0, 0, ColMode.None); foreach (double x in new[] { 18700.0, 19300 }) Put("Ladder side", K(ShapeKind.Box, 50, 4600, 50), "metal", x, 0, -14060, 0, 0, ColMode.None);
        foreach (double x in new[] { -6000.0, 6000, 20000 }) d.Add(new LightObj { Name = "Street lamp", L = new Light { Kind = LightKind.Spot, At = new(x, 5100, 1000), Dir = new(0, -1, 0), Rgb = [255, 190, 110], HalfReach = 5500, CosFull = .75, CosOuter = .35 } }); foreach (double x in new[] { -14000.0, -9000, -4000 }) d.Add(new LightObj { Name = "Neon", L = new Light { Kind = LightKind.Tube, At = new(x - 1200, 3900, -11500), Dir = new(1, 0, 0), Length = 2400, Rgb = [190, 220, 255], HalfReach = 3200 } }); d.Add(new LightObj { Name = "Hall shade", L = new Light { Kind = LightKind.Shade, Low = new(-18100, -100, -13900), High = new(100, 4250, -4100), At = new(-9000, 2000, -9000), Dir = new(0, -1, 0), Rgb = [0, 0, 0], Ambient = [46, 50, 60] } }); d.Add(new LightObj { Name = "Platform lamp", L = new Light { Kind = LightKind.Lamp, At = new(15000, 6200, -10000), Rgb = [255, 150, 90], HalfReach = 4500, Cube = 9000 } });
        d.Sun = new LightSet { SunDir = new(-.5, -.42, -.75), Sun = [118, 78, 52], Ambient = [58, 54, 70] }; d.Look = new Look { Fog = new(120, 84, 74), FogNear = 12000, FogFar = 190000, FogMost = 200, Back = new(150, 98, 78), SoldierSun = new(118, 78, 52), SoldierAmbient = new(58, 54, 70), SoldierDir = new(-2500, -2100, -3700), Far = 250000 };
        var f = new Finder(d); foreach (var (id, p, y) in PlacePlan.Make(d)) { var q = d.Own<PlaceObj>(id)!; q.P.Pos = p; if (y is { } v) q.Yaw = v; } f = new Finder(d); int n = 0; foreach (var c in f.Catches(3000)) { c.Zone = d.FreeId(0x86C700); c.Line = d.FreeId(0x28E100); c.Name = $"{c.Kind} {++n}"; d.Add(c); } uint corner = 0x13000; n = 0; foreach (var c in f.Corners([], () => corner++)) d.Add(new CornerObj { C = c, Name = $"Corner {++n}" }); d.ClearHistory(); return d;
    }
}
