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
        d.Add(new MeshObj { Name = Name(n), Key = Mark, Mesh = Sheet(w, l, tex), Pos = at.F, Role = Role.Level, Collide = ColMode.None });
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
            var top = new V3(z.Z.Center.X, Level(z), z.Z.Center.Z); var at = m.Position; double turn = Item.Wrap((m.Yaw ?? 0) - (z.Yaw ?? 0) + 180) - 180; var b = m.Mesh.Bounds(); double w = b.Size.X * m.Scale.X, l = b.Size.Z * m.Scale.Z; bool same = Math.Abs(w - 2 * z.Z.Half.X) < 1 && Math.Abs(l - 2 * z.Z.Half.Z) < 1; if ((at - top).Length < .5 && Math.Abs(turn) < .2 && same) continue;
            if (d.Fresh(m) && !d.Fresh(z)) { var q = d.Own<ZoneObj>(z.Id)!; q.Z.Center = new(at.X, q.Z.Center.Y, at.Z); q.Z.Half = new(w / 2, q.Z.Half.Y, l / 2); SetLevel(q, at.Y); q.Yaw = m.Yaw; }
            else { var q = d.Own<MeshObj>(m.Id)!; if (!same) { q.Mesh = Sheet(2 * z.Z.Half.X, 2 * z.Z.Half.Z, m.Mesh.Count > 0 ? m.Mesh.Tex[0] : 0); q.Scale = System.Numerics.Vector3.One; } q.Position = top; q.Yaw = z.Yaw; }
        }
    }

    // ---------------------------------------------------------------- kill zones
    const uint Die = 0x2ABFA6;
    /// <summary>Only the program module of the Ravine stages (n13) can let somebody die by a zone.</summary>
    public static bool CanKill(StageScript sc) => sc.G.Blocks().Any(b => b.Any(t => t.Class == Die));
    /// <summary>Kill zones on the map that the script does not watch get a routine of their own.</summary>
    public static void Guard(StageScript sc, MapDoc d)
    {
        if (!CanKill(sc)) return;
        var text = string.Concat(d.All<ZoneObj>().Select(z => z.Z.Id & 0xFFFFFF).Where(i => ZoneKind.Key(i)?.StartsWith("zone.kill") == true).Distinct().Where(i => !sc.Names(i)).Select(i => $"trap h{i:x6} h28dce6 -m h670d6b -F -e {{\n command h2abfa6\n}}\n"));
        if (text.Length > 0) Effects.AfterLevel(sc.G, Gcl.Parse(text));
    }
}
