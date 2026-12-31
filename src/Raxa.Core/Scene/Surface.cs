// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>What a collision face does (low 24 bits of its material word).</summary>
public static class Surface
{
    /// <summary>Not a file value: floor or wall, chosen by the slope.</summary>
    public const uint Auto = 0xFFFFFFFF;
    public const uint Wall = 0x212DF0, Floor = 0x292DF4, Fence = 0x210830, BulletsOnly = 0x010DC2, CrawlDoor = 0x010020, Rim = 0x020030, BodyOnly = 0x010030;

    public static readonly (string key, uint mat)[] Known =
    [
        ("surface.floor", Floor), ("surface.wall", Wall), ("surface.fence", Fence), ("surface.bullets", BulletsOnly), ("surface.body", BodyOnly), ("surface.crawl", CrawlDoor), ("surface.rim", Rim),
    ];

    /// <summary>A walking soldier is stopped (or carried) by it.</summary>
    public static bool Holds(uint m) => (m & 0x10) != 0 && (m & 0x20002) == 0;
    public static bool Bullets(uint m) => (m & 0x42) != 0;
    public static bool Camera(uint m) => (m & 0x82) != 0;
    public static bool LockOn(uint m) => (m & 0x2000) != 0 && (m & 2) == 0;
    public static int Slot(uint m) => (int)(m >> 28);
    public static uint WithSlot(uint m, int slot) => m & 0x0FFFFFFF | (uint)slot << 28;
    public static uint For(uint mat, V3 n) => mat != Auto ? mat : n.Y > .5 ? Floor : Wall;
}

/// <summary>Names of the box zones the game knows.</summary>
public static class ZoneKind
{
    public static readonly (string key, uint id, V3 half)[] Known =
    [
        ("zone.crawl", 0x7AFC08, new(1000, 250, 1000)), ("zone.indoor", 0x2826F3, new(4000, 2000, 4000)), ("zone.fence", 0xFEC3E9, new(1000, 1000, 500)), ("zone.hang", 0x8AABAE, new(1000, 1000, 500)),
        ("zone.kill", 0x0B30A5, new(5000, 1000, 5000)), ("zone.kill2", 0x33D650, new(5000, 1000, 5000)), ("zone.kill3", 0x87E4F6, new(5000, 1000, 5000)), ("zone.kill4", 0x775738, new(5000, 1000, 5000)), ("zone.hang2", 0x6AF576, new(1000, 1000, 500)), ("zone.water", 0xA25D19, new(5000, 1000, 5000)),
    ];
    public static string? Key(uint id) { foreach (var k in Known) if (k.id == (id & 0xFFFFFF)) return k.key; return null; }
}

/// <summary>Names of the places that the multiplayer rules use.</summary>
public static class PlaceNames
{
    public static readonly (string list, uint first, int count, int team)[] Lists =
    [
        ("DM", 0x6260E6, 12, 0), ("TDM1_A", 0x258BA6, 8, 1), ("TDM1_B", 0x258FA6, 8, 2), ("TDMR_A", 0x32155F, 8, 1), ("TDMR_B", 0x32195F, 8, 2),
        ("TCM1_A", 0xBCD39F, 8, 1), ("TCM1_B", 0xBCD79F, 8, 2), ("TCMR_A", 0x2B16C2, 8, 1), ("TCMR_B", 0x2B1AC2, 8, 2), ("CM_GOAL", 0xBBAB0A, 12, 0), ("TARGET", 0x23C894, 32, 0),
        ("KEROTAN", 0xF5B721, 1, 0), ("GOAL_A", 0x08B6E3, 1, 1), ("GOAL_B", 0x08B6E4, 1, 2), ("CAMERA", 0xA3E0C6, 1, 0),
    ];
    static readonly Dictionary<uint, (int list, int k)> By = Make();
    static Dictionary<uint, (int, int)> Make() { var d = new Dictionary<uint, (int, int)>(); for (int l = 0; l < Lists.Length; l++) for (int k = 1; k <= Lists[l].count; k++) d[Code(l, k)] = (l, k); return d; }
    /// <summary>Name word of place k (from 1): the names end in the decimal number.</summary>
    public static uint Code(int list, int k) => Lists[list].count == 1 ? Lists[list].first : (uint)(Lists[list].first + (k % 10 - 1) + (k / 10 << 5));
    public static bool Find(uint name, out int list, out int k) { bool r = By.TryGetValue(name & 0xFFFFFF, out var v); (list, k) = r ? v : (-1, 0); return r; }
    public static bool IsSpawn(int list) => list is >= 0 and < 9;
}

/// <summary>Makes wall corner nodes the way the stock maps place them.</summary>
public static class WallCorner
{
    /// <param name="at">Point on the wall line in the middle of the node.</param>
    /// <param name="n">Out of the wall.</param>
    /// <param name="a">What the wall does on side A: "end", "along" or "none".</param>
    public static ColCorner Node(uint id, V3 at, double floor, V3 n, double half, string a, string b, double height = 1000)
    {
        n = new V3(n.X, 0, n.Z).Unit; var sb = new V3(n.Z, 0, -n.X); var c = new V3(at.X, 0, at.Z) + n * 250; var p = c + n * 4155; uint code = 1;
        int[]? Side(int side, string kind, uint bit, uint off)
        {
            if (kind == "none") { code |= off; return null; }
            bool al = kind == "along"; if (al) code |= bit; double eu = al ? -(half + 3000) : half + 625, tu = al ? 1590 - half : half + 514;
            var (ey, ew, ty, tw) = al ? (100, 1957, -920, 3657) : (150, 25, -999, 4890);
            return [(int)(side * eu * sb.X - ew * n.X), ey, (int)(side * eu * sb.Z - ew * n.Z), (int)(side * tu * sb.X - tw * n.X), ty, (int)(side * tu * sb.Z - tw * n.Z)];
        }
        var A = Side(-1, a, 0x100, 4); var B = Side(1, b, 0x400, 2);
        return new ColCorner
        {
            Id = id, Code = code, Flag = 0x01802044, Half = new(Math.Abs(sb.X) * half + Math.Abs(n.X) * 250, height, Math.Abs(sb.Z) * half + Math.Abs(n.Z) * 250), Center = new(c.X, floor + height, c.Z), Place = new(p.X, floor + 2150, p.Z),
            Dir = [(int)(-4894 * n.X), -1023, (int)(-4894 * n.Z)], A = A, B = B, Yaw = (int)Math.Round(Math.Atan2(n.X, n.Z) / (2 * Math.PI) * 65536) & 0xFFFF,
        };
    }

    /// <summary>Nodes of a straight wall from p to q; free: the wall really ends there.</summary>
    public static List<ColCorner> Wall(Func<uint> id, V3 p, V3 q, double floor, V3 n, bool freeP, bool freeQ)
    {
        p = new(p.X, 0, p.Z); q = new(q.X, 0, q.Z); n = new V3(n.X, 0, n.Z).Unit; double L = (q - p).Length; if (L < 200 || !(freeP || freeQ)) return [];
        var t = (q - p) / L; bool qIsB = t.Dot(new V3(n.Z, 0, -n.X)) > 0;
        ColCorner N(V3 at, double half, string kp, string kq) => qIsB ? Node(id(), at, floor, n, half, kp, kq) : Node(id(), at, floor, n, half, kq, kp);
        if (L <= 2000) return [N((p + q) / 2, L / 2, freeP ? "end" : "none", freeQ ? "end" : "none")];
        var o = new List<ColCorner>(); if (freeP) o.Add(N(p + t * 500, 500, "end", "along")); if (freeQ) o.Add(N(q - t * 500, 500, "along", "end")); return o;
    }
}
