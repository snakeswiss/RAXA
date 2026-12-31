// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core;
using Raxa.Core.Exchange;
using Raxa.Core.Formats;
using Raxa.Core.Scene;

namespace Raxa.Tests;

/// <summary>A small map made by code: the tests use no file of a game.</summary>
public static class Sample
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

/// <summary>Pictures made by code for the test map.</summary>
public static class Patterns
{
    public static readonly string[] Names = ["concrete", "brick", "metal", "wood", "grass", "dirt", "tiles", "asphalt", "snow", "rock", "hazard", "window", "fence", "grate", "crate", "plaster"];
    public static uint Code(string n) => Hash.Str24("rx_" + n);

    static double Hash2(int x, int y, int s) { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1274126177); h = (h ^ h >> 13) * 1274126177; return ((h ^ h >> 16) & 0xFFFFFF) / (double)0xFFFFFF; }
    /// <summary>Noise that repeats every size pixels.</summary>
    static double Noise(double x, double y, int cell, int size, int s)
    {
        int n = Math.Max(1, size / cell); double u = x / cell, v = y / cell; int i = (int)Math.Floor(u), j = (int)Math.Floor(v); double fu = u - i, fv = v - j; fu = fu * fu * (3 - 2 * fu); fv = fv * fv * (3 - 2 * fv); double H(int a, int b) => Hash2(((a % n) + n) % n, ((b % n) + n) % n, s);
        return (H(i, j) * (1 - fu) + H(i + 1, j) * fu) * (1 - fv) + (H(i, j + 1) * (1 - fu) + H(i + 1, j + 1) * fu) * fv;
    }

    public static Picture Make(string name, int S = 128)
    {
        var px = new byte[4 * S * S]; double Fbm(double x, double y, int s) => Noise(x, y, S / 4, S, s) * .45 + Noise(x, y, S / 8, S, s + 1) * .3 + Noise(x, y, S / 16, S, s + 2) * .15 + Noise(x, y, S / 64, S, s + 3) * .1; double k = S / 128.0;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                double f = Fbm(x, y, name[0] * 7 + name.Length), g = Hash2(x, y, 5), X = x / k, Y = y / k; double r = 0, gr = 0, b = 0, a = 255; void C(double R, double G, double B, double m) { r = R * m; gr = G * m; b = B * m; }
                switch (name)
                {
                    case "concrete": C(150, 146, 138, .72 + .42 * f + .05 * g); if (X % 64 < 1 || Y % 64 < 1) { r *= .7; gr *= .7; b *= .7; } break;
                    case "brick": { int row = (int)(Y / 16); double bx = X + (row % 2) * 16; int col = (int)(bx / 32) % 4; bool joint = bx % 32 < 2 || Y % 16 < 2; double v = .75 + .3 * Hash2(col, row, 3) + .25 * (f - .5) + .06 * g; if (joint) C(150, 142, 130, .75 + .2 * f); else C(150, 82, 62, v); break; }
                    case "metal": { double v = .75 + .18 * Noise(x, y * 8, S / 4, S, 9) + .1 * f; if (X % 64 < 1.5 || Y % 64 < 1.5) v *= .55; else if (X % 64 < 3 || Y % 64 < 3) v *= 1.15; double rx = X % 64 - 6, ry = Y % 64 - 6; if (rx * rx + ry * ry < 5) v *= .7; C(122, 128, 134, v); break; }
                    case "wood": { int p = (int)(X / 32); double v = .7 + .3 * Noise(x * 6, y + p * 37, S / 4, S, 21 + p) + .12 * Hash2(p, 0, 4); if (X % 32 < 1.5) v *= .45; C(148, 108, 70, v); break; }
                    case "grass": C(86, 112, 56, .6 + .6 * f + .25 * g); break;
                    case "dirt": C(128, 104, 76, .65 + .55 * f + .1 * g); break;
                    case "tiles": { bool j = X % 32 < 1.5 || Y % 32 < 1.5; bool dark = ((int)(X / 32) + (int)(Y / 32)) % 2 == 0; C(dark ? 104 : 168, dark ? 112 : 166, dark ? 118 : 158, j ? .55 : .86 + .16 * f); break; }
                    case "asphalt": C(82, 82, 86, .7 + .3 * f + .25 * g); break;
                    case "snow": C(224, 232, 240, .86 + .14 * f); break;
                    case "rock": { double v = Math.Abs(Fbm(x, y, 77) - .5) * 2; C(126, 120, 112, .5 + .5 * f + .35 * v); break; }
                    case "hazard": { bool q = ((int)((X + Y) / 16)) % 2 == 0; double v = .8 + .25 * f; if (q) C(214, 168, 40, v); else C(42, 40, 38, v); break; }
                    case "window": { bool fr = X % 64 < 5 || Y % 64 < 5 || Math.Abs(X % 64 - 32) < 1.5; double v = .6 + .5 * (1 - Y % 64 / 64) + .1 * f; if (fr) C(92, 88, 82, .9); else C(74, 96, 116, v); break; }
                    case "fence": { double u = (X + Y) % 16, w = ((X - Y) % 16 + 16) % 16; bool wire = u < 2 || w < 2 || Y < 4 || X % 128 < 3; if (wire) C(150, 154, 158, .8 + .2 * f); else { C(120, 122, 124, 1); a = 0; } break; }
                    case "grate": { bool bar = X % 16 < 4 || Y % 64 < 5; if (bar) C(112, 114, 116, .75 + .3 * f); else { C(60, 60, 62, 1); a = 0; } break; }
                    case "crate": { bool edge = X < 10 || Y < 10 || X > 117 || Y > 117, diag = Math.Abs(X - Y) < 8; double v = .7 + .3 * Noise(x * (edge || diag ? 1 : 5), y, S / 4, S, 31); if (!edge && !diag && X % 24 < 1.5) v *= .5; if (edge && (Math.Abs(X - 10) < 1.2 || Math.Abs(Y - 10) < 1.2 || Math.Abs(X - 117) < 1.2 || Math.Abs(Y - 117) < 1.2)) v *= .6; C(150, 122, 80, edge || diag ? v * 1.08 : v * .92); break; }
                    default: C(186, 178, 160, .82 + .2 * f + .03 * g); if (Fbm(x, y, 55) > .72) C(140, 130, 116, .9); break;
                }
                int i = 4 * (y * S + x); px[i] = (byte)Math.Clamp(r, 0, 255); px[i + 1] = (byte)Math.Clamp(gr, 0, 255); px[i + 2] = (byte)Math.Clamp(b, 0, 255); px[i + 3] = (byte)a;
            }
        return new Picture(S, S, px) { Name = "rx_" + name };
    }

    /// <summary>Code of a pattern, put into the document when it is not there yet.</summary>
    public static uint Use(MapDoc d, string name) { uint c = Code(name); if (!d.Textures.ContainsKey(c)) d.SetTexture(c, Make(name), "rx_" + name, 16); return c; }
}
