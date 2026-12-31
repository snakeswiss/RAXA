// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>Water: a zone whose top is the level, and a surface to see. The game makes splashes and rings where somebody or something falls through the level.</summary>
public static class Water
{
    public const uint Id = 0xA25D19;
    const string Mark = "water";
    public static bool Is(ZoneObj z) => (z.Z.Id & 0xFFFFFF) == Id;
    public static double Level(ZoneObj z) => z.Z.Center.Y + z.Z.Half.Y;
    public static MeshObj? Surface(MapDoc d, ZoneObj z) => d.All<MeshObj>().FirstOrDefault(m => m.Key == Mark && m.Name == z.Name);
    static ZoneObj? ZoneOf(MapDoc d, MeshObj m) => d.All<ZoneObj>().FirstOrDefault(z => Is(z) && z.Name == m.Name);

    static Soup Sheet(double w, double l, uint tex) => new ShapeSpec(ShapeKind.Floor) { W = w, D = l, H = 0, Tile = 8000, Detail = 4000, Tex = tex }.Make();

    /// <summary>Water with its surface at the height of at. depth: from the surface down to the end of the zone.</summary>
    public static ZoneObj Add(MapDoc d, V3 at, double w, double l, double depth, uint tex)
    {
        int n = 1; while (d.All<ZoneObj>().Any(z => z.Name == Name(n))) n++; static string Name(int n) => Tr.T("Water") + " " + n;
        d.Add(new MeshObj { Name = Name(n), Key = Mark, Mesh = Sheet(w, l, tex), Pos = at.F, From = at, Role = Role.Level, Collide = ColMode.None });
        return d.Add(new ZoneObj { Name = Name(n), Z = new ColZone { Id = Id, Center = at - new V3(0, depth / 2, 0), Half = new(w / 2, depth / 2, l / 2) } });
    }

    /// <summary>The level moves, the ground of the water stays.</summary>
    public static void SetLevel(ZoneObj z, double y) { double low = Math.Min(z.Z.Center.Y - z.Z.Half.Y, y - 200); z.Z.Center = new(z.Z.Center.X, (y + low) / 2, z.Z.Center.Z); z.Z.Half = new(z.Z.Half.X, (y - low) / 2, z.Z.Half.Z); z.Changed(); }

    /// <summary>Surface and zone stay together, whichever was moved or sized in this step.</summary>
    public static void Sync(MapDoc d)
    {
        foreach (var m in d.All<MeshObj>().Where(m => m.Key == Mark).ToList())
        {
            if (ZoneOf(d, m) is not { } z) { if (d.Fresh(m)) continue; d.Remove(m.Id); continue; }
            var top = new V3(z.Z.Center.X, Level(z), z.Z.Center.Z); var at = m.Position; double turn = Item.Wrap((m.Yaw ?? 0) - (z.Yaw ?? 0) + 180) - 180; var b = m.Mesh.Bounds(); double w = b.Size.X * m.Scale.X, l = b.Size.Z * m.Scale.Z; bool same = Math.Abs(w - 2 * z.Z.Half.X) < 1 && Math.Abs(l - 2 * z.Z.Half.Z) < 1; if ((at - top).Length < .5 && Math.Abs(turn) < .2 && same && Math.Abs(m.From.Y - top.Y) < .5) continue; double was = m.From.Y; bool lead = d.Fresh(m) && !d.Fresh(z) && !((at - top).Length < .5 && same && Math.Abs(turn) < .2);
            if (lead) { var q = d.Own<ZoneObj>(z.Id)!; q.Z.Center = new(at.X, q.Z.Center.Y, at.Z); q.Z.Half = new(w / 2, q.Z.Half.Y, l / 2); SetLevel(q, at.Y); q.Yaw = m.Yaw; }
            else if ((at - top).Length >= .5 || Math.Abs(turn) >= .2 || !same) { var q = d.Own<MeshObj>(m.Id)!; if (!same) { q.Mesh = Sheet(2 * z.Z.Half.X, 2 * z.Z.Half.Z, m.Mesh.Count > 0 ? m.Mesh.Tex[0] : 0); q.Scale = System.Numerics.Vector3.One; } q.Position = top; q.Yaw = z.Yaw; }
            z = d.Find(z.Id) as ZoneObj ?? z; if (Deadly(d, z) is { } k) SetDeadly(d, z, was - (k.Z.Center.Y + k.Z.Half.Y)); d.Own<MeshObj>(m.Id)!.From = new(z.Z.Center.X, Level(z), z.Z.Center.Z);
        }
    }

    // ---------------------------------------------------------------- deadly falls
    public const uint KillId = 0x33D650;
    /// <summary>The program module of the Ravine stages (n13) and its script let everybody die who falls into the zone.</summary>
    public static bool CanKill(StageScript sc) => sc.Names(KillId);
    public static bool IsDeadly(ZoneObj z) => (z.Z.Id & 0xFFFFFF) == KillId;
    const string Mate = " +";
    /// <summary>The deadly part of some water: it moves with the level.</summary>
    public static ZoneObj? Deadly(MapDoc d, ZoneObj z) => d.All<ZoneObj>().FirstOrDefault(k => IsDeadly(k) && k.Name == z.Name + Mate);
    /// <summary>depth: how far under the surface it begins; below 0 = nobody dies.</summary>
    public static void SetDeadly(MapDoc d, ZoneObj z, double depth)
    {
        var k = Deadly(d, z); if (depth < 0) { if (k != null) d.Remove(k.Id); return; } double top = Level(z) - depth, low = Math.Min(z.Z.Center.Y - z.Z.Half.Y, top - 1000);
        var box = new ColZone { Id = KillId, Center = new(z.Z.Center.X, (top + low) / 2, z.Z.Center.Z), Half = new(z.Z.Half.X, (top - low) / 2, z.Z.Half.Z), Yaw = z.Z.Yaw }; if (k != null) d.Own<ZoneObj>(k.Id)!.Z = box; else d.Add(new ZoneObj { Name = z.Name + Mate, Z = box });
    }
}
