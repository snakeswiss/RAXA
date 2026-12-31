// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;

namespace Raxa.Core.Formats;

public enum LightKind { Lamp = 1, Spot = 2, Tube = 4, Shade = 0x20 }

/// <summary>One light of the stage.</summary>
public sealed class Light
{
    public LightKind Kind = LightKind.Lamp;
    public V3 At, Dir = new(0, -1, 0), High, Low;
    public byte[] Rgb = [255, 200, 140], Ambient = [40, 40, 50];
    public double HalfReach = 3000, Length = 1000, CosFull = .9, CosOuter = .7, Cube = 3000;
    /// <summary>0x100 moving objects, 0x200 the level, 0x8000 off.</summary>
    public uint For = 0x300;
    public bool Level => (For & 0x8200) == 0x200;
    public Light Clone() { var l = (Light)MemberwiseClone(); l.Rgb = [.. Rgb]; l.Ambient = [.. Ambient]; return l; }

    /// <summary>Box the game tests first, made anew from the reach.</summary>
    public (V3 hi, V3 lo) Bounds()
    {
        if (Kind == LightKind.Shade) return (High, Low);
        var r = V3.One * (Kind == LightKind.Lamp ? Cube : 2 * HalfReach);
        var b = new Box(At - r, At + r);
        if (Kind == LightKind.Tube) { var e = At + Dir * Length; b.Add(e - r); b.Add(e + r); }
        return (b.Hi, b.Lo);
    }
    /// <summary>What the lamp gives a point with this direction.</summary>
    public Vector3 On(Vector3 p, Vector3 n)
    {
        var at = At.F; if (Kind == LightKind.Tube) { var d = Dir.F; at += d * Math.Clamp(Vector3.Dot(p - at, d), 0, (float)Length); }
        var u = p - at; float r = u.Length(), R = (float)(2 * HalfReach); if (r >= R || r < 1e-3f) return default; u /= r;
        float k = 1.5f * MathF.Max(0, -Vector3.Dot(n, u)) * (R - r) / R;
        if (Kind == LightKind.Spot) k *= Math.Clamp((Vector3.Dot(u, Dir.F) - (float)CosOuter) / MathF.Max(1e-4f, (float)(CosFull - CosOuter)), 0, 1);
        return new Vector3(Rgb[0], Rgb[1], Rgb[2]) * k;
    }
}

/// <summary>Stage light file (.lt2) of MGS3, MGO1, MPO and MPO+.</summary>
public sealed class LightSet
{
    public V3 SunDir = new(-.4, -.8, -.4);
    public byte[] Sun = [90, 90, 80], Ambient = [60, 64, 70];
    public List<Light> Lights = [];
    /// <summary>Fullest mesh of a stock map: the game copies the lights of a mesh without a limit check.</summary>
    public const int StockMeshBytes = 7504;

    static float Luma(byte[] c) => (float)((0.3 * c[0] + 0.59 * c[1] + 0.11 * c[2]) / 255);
    static int Size(LightKind k) => k switch { LightKind.Lamp => 0x20, LightKind.Shade => 0x40, _ => 0x50 };

    public static LightSet Read(byte[] b)
    {
        var r = new Bin(b); var s = new LightSet { SunDir = r.Vec(0), Sun = r.Bytes(16, 3), Ambient = r.Bytes(20, 3) }; int n = r.I32(24);
        if (n is < 0 or > 4096 || 0x20 + 0x30 * n > b.Length) throw new FormatException("not an LT2 light file");
        for (int g = 0; g < n; g++)
        {
            int o = 0x20 + 0x30 * g, cnt = r.I32(o + 32), kind = r.I32(o + 36) & 0xFF, off = r.I32(o + 40);
            if (kind == 0x10) continue;                                    // dark blob, not used by the PSP files
            if (kind is not (1 or 2 or 4 or 0x20)) throw new FormatException($"light kind {kind:X}");
            var k = (LightKind)kind;
            for (int i = 0; i < cnt; i++)
            {
                int q = off + i * Size(k); var l = new Light { Kind = k };
                if (k == LightKind.Lamp) { l.At = r.Vec(q); l.Rgb = r.Bytes(q + 16, 3); l.HalfReach = r.F32(q + 20); l.Cube = r.F32(q + 24); l.For = r.U32(q + 28); }
                else
                {
                    l.High = r.Vec(q); l.Low = r.Vec(q + 16);
                    if (k == LightKind.Shade) { l.Dir = r.Vec(q + 32); l.Rgb = r.Bytes(q + 48, 3); l.Ambient = r.Bytes(q + 52, 3); l.For = r.U32(q + 60); l.At = (l.High + l.Low) / 2; }
                    else
                    {
                        l.At = r.Vec(q + 32); l.Dir = r.Vec(q + 48); l.Rgb = r.Bytes(q + 64, 3); l.For = r.U32(q + 76);
                        if (k == LightKind.Spot) { l.HalfReach = r.F32(q + 60); l.CosFull = r.F32(q + 68); l.CosOuter = r.F32(q + 72); } else { l.Length = r.F32(q + 60); l.HalfReach = r.F32(q + 68); }
                    }
                }
                s.Lights.Add(l);
            }
        }
        return s;
    }

    public byte[] Write()
    {
        // lights of one kind and purpose within 24 m share a group: the game tests the group's box first
        var G = Lights.GroupBy(l => (l.Kind, l.For, l.Kind == LightKind.Shade && false ? 0 : (int)Math.Floor(l.At.X / 24000), (int)Math.Floor(l.At.Z / 24000))).OrderBy(g => g.Key.Kind).ToList();
        var w = new Buf(); w.Vec(SunDir.Unit).F32(Luma(Sun)).Add(Sun).U8(0).Add(Ambient).U8(0).I32(G.Count).I32(0);
        int off = 0x20 + 0x30 * G.Count; var d = new Buf();
        foreach (var g in G)
        {
            var hi = new V3(-1e30, -1e30, -1e30); var lo = -hi; int at = off + d.Length;
            foreach (var l in g)
            {
                var (h, m) = l.Bounds(); hi = hi.Max(h); lo = lo.Min(m);
                if (l.Kind == LightKind.Lamp) { d.Vec(l.At).F32(Luma(l.Rgb)).Add(l.Rgb).U8(0).F32(l.HalfReach).F32(l.Cube).U32(l.For); continue; }
                d.Vec(h).F32(1).Vec(m).F32(1);
                if (l.Kind == LightKind.Shade) d.Vec(l.Dir.Unit).F32(1).Add(l.Rgb).U8(0).Add(l.Ambient).U8(0).F32(Luma(l.Rgb)).U32(l.For);
                else
                {
                    d.Vec(l.At).F32(Luma(l.Rgb)).Vec(l.Dir.Unit).F32(l.Kind == LightKind.Spot ? l.HalfReach : l.Length).Add(l.Rgb).U8(0);
                    if (l.Kind == LightKind.Spot) d.F32(l.CosFull).F32(l.CosOuter); else d.F32(l.HalfReach).I32(0);
                    d.U32(l.For);
                }
            }
            w.Vec(hi).F32(0).Vec(lo).F32(0).I32(g.Count()).I32((int)g.Key.Kind).I32(at).I32(0);
        }
        return w.Add(d.Span).ToArray();
    }

    /// <summary>
    /// Colour the game gives a point of the level while it loads, 128 = the picture's own brightness: ambient + sun of the first shade box
    /// round the point (else the header's), plus 1.5 x every lamp in reach.
    /// </summary>
    public Vector3 At(Vector3 p, Vector3 n, List<Light>? near = null)
    {
        near ??= Lights; if (n.LengthSquared() > 1e-9f) n = Vector3.Normalize(n);
        var sun = Sun; var amb = Ambient; var dir = SunDir;
        foreach (var l in near)
            if (l.Kind == LightKind.Shade && l.Level && p.X <= l.High.X + 10 && p.X >= l.Low.X - 10 && p.Y <= l.High.Y + 10 && p.Y >= l.Low.Y - 10 && p.Z <= l.High.Z + 10 && p.Z >= l.Low.Z - 10) { sun = l.Rgb; amb = l.Ambient; dir = l.Dir; break; }
        var c = new Vector3(amb[0], amb[1], amb[2]) + new Vector3(sun[0], sun[1], sun[2]) * MathF.Max(0, -Vector3.Dot(n, dir.F));
        foreach (var l in near)
        {
            if (!l.Level || l.Kind == LightKind.Shade) continue;
            c += l.On(p, n);
        }
        return Vector3.Min(c, new Vector3(255));
    }

    /// <summary>Most light data one box of the level gets, in bytes.</summary>
    public int Load(Box mesh) => Lights.Where(l => l.Level).Where(l => { var (h, o) = l.Bounds(); return new Box(o, h).Meets(mesh); }).Sum(l => Size(l.Kind));
}
