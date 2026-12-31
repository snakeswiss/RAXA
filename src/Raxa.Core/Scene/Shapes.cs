// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;

namespace Raxa.Core.Scene;

public enum ShapeKind { Floor, Wall, Box, Ramp, Stairs, Pillar, Doorway, Room, Railing, Fence, Roof }

/// <summary>Building blocks. Origin: middle of the base. Sizes in world units (1000 = 1 m).</summary>
public sealed record ShapeSpec(ShapeKind Kind)
{
    public double W { get; init; } = 4000; public double H { get; init; } = 3000; public double D { get; init; } = 4000;
    /// <summary>Wall thickness, depth of a railing.</summary>
    public double T { get; init; } = 200;
    /// <summary>Steps of stairs, sides of a pillar.</summary>
    public int N { get; init; } = 8;
    /// <summary>World size of one picture repeat.</summary>
    public double Tile { get; init; } = 2000;
    /// <summary>Longest edge: lamps light the corners of the faces, so large faces need some in between.</summary>
    public double Detail { get; init; } = 2500;
    public uint Tex { get; init; }

    public static ShapeSpec Default(ShapeKind k) => k switch
    {
        ShapeKind.Floor => new(k) { W = 8000, D = 8000, H = 0 }, ShapeKind.Wall => new(k) { W = 6000, H = 3000, D = 300 }, ShapeKind.Box => new(k) { W = 1000, H = 1000, D = 1000, Tile = 1000 }, ShapeKind.Ramp => new(k) { W = 2000, H = 2000, D = 4000 },
        ShapeKind.Stairs => new(k) { W = 2000, H = 2000, D = 3000, N = 8 }, ShapeKind.Pillar => new(k) { W = 600, H = 3000, D = 600, N = 8 }, ShapeKind.Doorway => new(k) { W = 4000, H = 3000, D = 300, T = 1200 }, ShapeKind.Room => new(k) { W = 8000, H = 3000, D = 8000, T = 300 },
        ShapeKind.Railing => new(k) { W = 4000, H = 1000, D = 100, T = 60 }, ShapeKind.Fence => new(k) { W = 4000, H = 2500, D = 0 }, _ => new(k) { W = 8000, D = 8000, H = 2000 },
    };

    public Soup Make()
    {
        var s = new Soup(); double w = W / 2, d = D / 2;
        switch (Kind)
        {
            case ShapeKind.Floor: Quad(s, new(-w, 0, d), new(w, 0, d), new(w, 0, -d), new(-w, 0, -d)); if (H > 0) Block(s, new(-w, -H, -d), new(w, 0, d), "xXzZy"); break;
            case ShapeKind.Wall: case ShapeKind.Box: Block(s, new(-w, 0, -d), new(w, H, d), Kind == ShapeKind.Box ? "xXzZYy" : "xXzZY"); break;
            case ShapeKind.Ramp:
                Quad(s, new(-w, 0, d), new(w, 0, d), new(w, H, -d), new(-w, H, -d)); Quad(s, new(w, 0, -d), new(-w, 0, -d), new(-w, H, -d), new(w, H, -d)); Tri(s, new(-w, 0, -d), new(-w, 0, d), new(-w, H, -d)); Tri(s, new(w, 0, d), new(w, 0, -d), new(w, H, -d)); break;
            case ShapeKind.Stairs:
                int n = Math.Clamp(N, 1, 64); for (int i = 0; i < n; i++) { double z0 = d - D * i / n, z1 = d - D * (i + 1) / n, y0 = H * i / n, y1 = H * (i + 1) / n; Quad(s, new(-w, y0, z0), new(w, y0, z0), new(w, y1, z0), new(-w, y1, z0)); Quad(s, new(-w, y1, z0), new(w, y1, z0), new(w, y1, z1), new(-w, y1, z1)); Quad(s, new(-w, 0, z1), new(-w, 0, z0), new(-w, y1, z0), new(-w, y1, z1)); Quad(s, new(w, 0, z0), new(w, 0, z1), new(w, y1, z1), new(w, y1, z0)); }
                Quad(s, new(w, 0, -d), new(-w, 0, -d), new(-w, H, -d), new(w, H, -d)); break;
            case ShapeKind.Pillar:
                int m = Math.Clamp(N, 3, 32); V3 P(int i, double y) { double a = 2 * Math.PI * i / m; return new(Math.Sin(a) * w, y, Math.Cos(a) * d); }
                for (int i = 0; i < m; i++) { Quad(s, P(i, 0), P(i + 1, 0), P(i + 1, H), P(i, H), m > 6); Tri(s, new(0, H, 0), P(i, H), P(i + 1, H)); } break;
            case ShapeKind.Doorway: { double o = Math.Min(T / 2, w - 100), top = Math.Min(2200, H - 100); Block(s, new(-w, 0, -d), new(-o, H, d), "xXzZY"); Block(s, new(o, 0, -d), new(w, H, d), "xXzZY"); Block(s, new(-o, top, -d), new(o, H, d), "zZYy"); break; }
            case ShapeKind.Room: { double t = T; Block(s, new(-w, 0, -d), new(w, H, -d + t), "zZxXY"); Block(s, new(-w, 0, d - t), new(w, H, d), "zZxXY"); Block(s, new(-w, 0, -d + t), new(-w + t, H, d - t), "xXY"); Block(s, new(w - t, 0, -d + t), new(w, H, d - t), "xXY"); Quad(s, new(-w + t, 0, d - t), new(w - t, 0, d - t), new(w - t, 0, -d + t), new(-w + t, 0, -d + t)); break; }
            case ShapeKind.Railing: { double t = Math.Max(T, 30); int k = Math.Max(1, (int)Math.Round(W / 1500)); foreach (double y in new[] { H - t, H * .5 }) Block(s, new(-w, y, -t / 2), new(w, y + t, t / 2), "zZYyxX"); for (int i = 0; i <= k; i++) { double x = -w + t / 2 + (W - t) * i / k; Block(s, new(x - t / 2, 0, -t / 2), new(x + t / 2, H - t, t / 2), "xXzZ"); } break; }
            case ShapeKind.Fence: { int a = s.Count; Quad(s, new(-w, 0, 0), new(w, 0, 0), new(w, H, 0), new(-w, H, 0)); for (int i = a; i < s.Count; i++) s.Mode[i] = Draw.Cutout | Draw.BothSides; break; }
            case ShapeKind.Roof: Quad(s, new(-w, 0, d), new(w, 0, d), new(w, H, 0), new(-w, H, 0)); Quad(s, new(w, 0, -d), new(-w, 0, -d), new(-w, H, 0), new(w, H, 0)); Tri(s, new(-w, 0, -d), new(-w, 0, d), new(-w, H, 0)); Tri(s, new(w, 0, d), new(w, 0, -d), new(w, H, 0)); Quad(s, new(-w, 0, -d), new(w, 0, -d), new(w, 0, d), new(-w, 0, d)); break;
        }
        s.Orient(); return s;
    }

    void Block(Soup s, V3 a, V3 b, string sides)
    {
        if (sides.Contains('x')) Quad(s, new(a.X, a.Y, a.Z), new(a.X, a.Y, b.Z), new(a.X, b.Y, b.Z), new(a.X, b.Y, a.Z)); if (sides.Contains('X')) Quad(s, new(b.X, a.Y, b.Z), new(b.X, a.Y, a.Z), new(b.X, b.Y, a.Z), new(b.X, b.Y, b.Z));
        if (sides.Contains('z')) Quad(s, new(b.X, a.Y, a.Z), new(a.X, a.Y, a.Z), new(a.X, b.Y, a.Z), new(b.X, b.Y, a.Z)); if (sides.Contains('Z')) Quad(s, new(a.X, a.Y, b.Z), new(b.X, a.Y, b.Z), new(b.X, b.Y, b.Z), new(a.X, b.Y, b.Z));
        if (sides.Contains('Y')) Quad(s, new(a.X, b.Y, b.Z), new(b.X, b.Y, b.Z), new(b.X, b.Y, a.Z), new(a.X, b.Y, a.Z)); if (sides.Contains('y')) Quad(s, new(a.X, a.Y, a.Z), new(b.X, a.Y, a.Z), new(b.X, a.Y, b.Z), new(a.X, a.Y, b.Z));
    }

    Vector2 Uv(V3 p, V3 n) { var a = n.Abs; var (u, v) = a.Y >= a.X && a.Y >= a.Z ? (p.X, p.Z) : a.X > a.Z ? (n.X > 0 ? -p.Z : p.Z, -p.Y) : (n.Z > 0 ? p.X : -p.X, -p.Y); return new((float)(u / Tile), (float)(v / Tile)); }

    void Tri(Soup s, V3 a, V3 b, V3 c) { var n = (b - a).Cross(c - a).Unit; int t = s.Add(Tex, Draw.Solid); s.Corner(t, 0, a.F, n.F, Uv(a, n)); s.Corner(t, 1, b.F, n.F, Uv(b, n)); s.Corner(t, 2, c.F, n.F, Uv(c, n)); }

    void Quad(Soup s, V3 a, V3 b, V3 c, V3 d, bool round = false)
    {
        var n = V3.Newell([a, b, c, d]).Unit; if (n.Length < .5) return; int nu = Math.Max(1, (int)Math.Ceiling(Math.Max((b - a).Length, (c - d).Length) / Detail - 1e-6)), nv = Math.Max(1, (int)Math.Ceiling(Math.Max((d - a).Length, (c - b).Length) / Detail - 1e-6));
        V3 P(int i, int j) { double u = (double)i / nu, v = (double)j / nv; return (a * (1 - u) + b * u) * (1 - v) + (d * (1 - u) + c * u) * v; }
        V3 N(V3 p) => round ? new V3(p.X, 0, p.Z).Unit : n;
        for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { V3 p = P(i, j), q = P(i + 1, j), r = P(i + 1, j + 1), o = P(i, j + 1); foreach (var (x, y, z) in new[] { (p, q, r), (p, r, o) }) { int t = s.Add(Tex, Draw.Solid); s.Corner(t, 0, x.F, N(x).F, Uv(x, n)); s.Corner(t, 1, y.F, N(y).F, Uv(y, n)); s.Corner(t, 2, z.F, N(z).F, Uv(z, n)); } }
    }
}

/// <summary>Pictures made by code, so that a new map can start without any file.</summary>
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
