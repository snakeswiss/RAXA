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

    Vector2 Uv(V3 p, V3 n) { var a = n.Abs; p = new(p.X + W / 2, p.Y, p.Z + D / 2); var (u, v) = a.Y >= a.X && a.Y >= a.Z ? (p.X, p.Z) : a.X > a.Z ? (n.X > 0 ? -p.Z : p.Z, -p.Y) : (n.Z > 0 ? p.X : -p.X, -p.Y); return new((float)(u / Tile), (float)(v / Tile)); }

    void Tri(Soup s, V3 a, V3 b, V3 c) { var n = (b - a).Cross(c - a).Unit; int t = s.Add(Tex, Draw.Solid); s.Corner(t, 0, a.F, n.F, Uv(a, n)); s.Corner(t, 1, b.F, n.F, Uv(b, n)); s.Corner(t, 2, c.F, n.F, Uv(c, n)); }

    void Quad(Soup s, V3 a, V3 b, V3 c, V3 d, bool round = false)
    {
        var n = V3.Newell([a, b, c, d]).Unit; if (n.Length < .5) return; int nu = Math.Max(1, (int)Math.Ceiling(Math.Max((b - a).Length, (c - d).Length) / Detail - 1e-6)), nv = Math.Max(1, (int)Math.Ceiling(Math.Max((d - a).Length, (c - b).Length) / Detail - 1e-6));
        V3 P(int i, int j) { double u = (double)i / nu, v = (double)j / nv; return (a * (1 - u) + b * u) * (1 - v) + (d * (1 - u) + c * u) * v; }
        V3 N(V3 p) => round ? new V3(p.X, 0, p.Z).Unit : n;
        for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { V3 p = P(i, j), q = P(i + 1, j), r = P(i + 1, j + 1), o = P(i, j + 1); foreach (var (x, y, z) in new[] { (p, q, r), (p, r, o) }) { int t = s.Add(Tex, Draw.Solid); s.Corner(t, 0, x.F, N(x).F, Uv(x, n)); s.Corner(t, 1, y.F, N(y).F, Uv(y, n)); s.Corner(t, 2, z.F, N(z).F, Uv(z, n)); } }
    }
}

/// <summary>The grey of a surface that has no picture yet.</summary>
public static class Plain
{
    public const string Name = "plain"; public static readonly uint Code = Hash.Str24("rx_plain");
    /// <summary>Puts it into the document when it is not there yet.</summary>
    public static uint Use(MapDoc d) { if (!d.Textures.ContainsKey(Code)) { var px = new byte[4 * 16 * 16]; for (int i = 0; i < px.Length; i++) px[i] = i % 4 == 3 ? (byte)255 : (byte)160; d.SetTexture(Code, new Picture(16, 16, px) { Name = "rx_plain" }, "rx_plain", 16); } return Code; }
}
