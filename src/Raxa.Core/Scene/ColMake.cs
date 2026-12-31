// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>Collision from models.</summary>
public static class ColMake
{
    /// <summary>Faces in the world. least: pieces smaller than this in every direction are left out.</summary>
    public static List<ColFace> From(MeshObj m, double least = 250)
    {
        var o = new List<ColFace>(); if (m.Collide == ColMode.None || m.Mesh.Count == 0) return o; uint slot = (uint)Math.Clamp(m.Sound, 0, 15) << 28;
        if (m.Collide == ColMode.Box)
        {
            var b = m.Mesh.Bounds(); var mt = m.Matrix; V3 P(int i) => new V3((i & 1) != 0 ? b.Hi.X : b.Lo.X, (i & 2) != 0 ? b.Hi.Y : b.Lo.Y, (i & 4) != 0 ? b.Hi.Z : b.Lo.Z).Transform(mt); bool flip = mt.GetDeterminant() < 0;
            foreach (var q in new[] { new[] { 2, 6, 7, 3 }, [0, 1, 5, 4], [4, 5, 7, 6], [1, 0, 2, 3], [5, 1, 3, 7], [0, 4, 6, 2] }) { var v = q.Select(P).ToArray(); if (flip) Array.Reverse(v); var n = V3.Newell(v); if (n.Length < 1) continue; o.Add(new ColFace { V = v, Mat = Surface.For(m.ColMat, n.Unit) & 0x0FFFFFFF | slot }); }
            return o;
        }
        var w = m.World(); var piece = w.Pieces(out int np, 2); var size = Enumerable.Repeat(Box.Empty, np).ToArray(); for (int t = 0; t < w.Count; t++) for (int k = 0; k < 3; k++) size[piece[t]].Add(V3.From(w.P[3 * t + k]));
        // a fence of one sheet stops from both sides; many models bring a second sheet for the back
        static bool Sheet(Draw d) => (d & (Draw.Cutout | Draw.OneSide)) == Draw.Cutout; static (int, int, int) Mid(Soup s, int t) { var c = (s.P[3 * t] + s.P[3 * t + 1] + s.P[3 * t + 2]) / 30; return ((int)MathF.Round(c.X), (int)MathF.Round(c.Y), (int)MathF.Round(c.Z)); }
        var sheets = Enumerable.Range(0, w.Count).Where(t => Sheet(w.Mode[t])).CountBy(t => Mid(w, t)).ToDictionary();
        for (int t = 0; t < w.Count; t++)
        {
            if ((w.Mode[t] & (Draw.Late | Draw.Decal)) != 0 || size[piece[t]].Size.MaxPart < least) continue; var v = new[] { V3.From(w.P[3 * t]).Round, V3.From(w.P[3 * t + 1]).Round, V3.From(w.P[3 * t + 2]).Round }; var n = V3.Newell(v); if (n.Length < 100) continue;
            uint mat = m.ColMat != Surface.Auto ? m.ColMat : (w.Mode[t] & Draw.Cutout) != 0 && Math.Abs(n.Unit.Y) < .5 ? Surface.Fence : Surface.For(Surface.Auto, n.Unit); o.Add(new ColFace { V = v, Mat = mat & 0x0FFFFFFF | slot }); if (Sheet(w.Mode[t]) && sheets[Mid(w, t)] == 1) o.Add(new ColFace { V = [v[0], v[2], v[1]], Mat = mat & 0x0FFFFFFF | slot });
        }
        return FaceMerge.Run(o);
    }

    /// <summary>Makes or renews the collision that belongs to a model. Call inside a change.</summary>
    public static void Update(MapDoc d, MeshObj m)
    {
        var old = d.All<ColObj>().FirstOrDefault(c => c.From == m.Id); var f = From(m); if (f.Count == 0) { if (old != null) d.Remove(old.Id); return; }
        if (old != null) { var c = d.Own<ColObj>(old.Id)!; c.Faces = f; c.Touch(); } else d.Add(new ColObj { Name = m.Name, From = m.Id, Faces = f });
    }
}
