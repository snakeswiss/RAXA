// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>Things that the program of a versus stage makes from models: trucks, boxes, gates, locker doors. In missions <see cref="Mission"/> reads them.</summary>
public static class Fixtures
{
    /// <summary>Record of a model that belongs here.</summary>
    public const int Mark = -4;
    static List<(string key, Ran a)> Of(Gcx g) { var run = new GclRun(g); var k = Mission.Keys(run); return run.All.Select((a, i) => (k[i], a)).Where(x => x.a.Cmd == GclRun.Chara && x.a.Class is Mission.ActorClass or Mission.SolidClass).ToList(); }
    static uint Seat(Ran a) { foreach (char c in "Te") if (a.Opt(c)?.FirstOrDefault(v => v.Kind == Val.Kinds.Name) is { } v && v.Name != 0) return v.Name; return 0; }
    static V3? At(Ran a) => a.Opt('p') is { Count: > 2 } p && p.Take(3).All(v => v.Known && v.Kind == Val.Kinds.Number) ? new(p[0].N, p[1].N, p[2].N) : null;
    static bool Free(Ran a) => a.Opt('p') is { Count: > 2 } p && p.Take(3).All(v => v.Src != null && v.Factor != 0);

    public static void Read(MapDoc d, Gcx g, Stage st)
    {
        var models = st.All().Where(f => f.name.EndsWith(".mdp") && Mdp.Is(f.data)).GroupBy(f => Hash.Str24(f.name[..^4])).ToDictionary(x => x.Key, x => x.First()); var places = d.All<PlaceObj>().GroupBy(p => p.P.Name).ToDictionary(x => x.Key, x => x.First()); var seen = new HashSet<string>(); var keys = new List<string>();
        foreach (var (key, a) in Of(g))
        {
            if (a.Class != Mission.ActorClass) continue; uint model = (a.Opt('m') ?? a.Opt('E'))?.FirstOrDefault(v => v.Kind == Val.Kinds.Name).Name ?? 0; if (!models.TryGetValue(model, out var f)) continue; uint seat = Seat(a); var p = seat != 0 ? places.GetValueOrDefault(seat) : null; if ((p?.P.Pos ?? At(a)) is not { } at) continue;
            double way = p?.Yaw ?? (a.Opt('r') is { Count: > 2 } r && r[1].Known && r[1].Kind == Val.Kinds.Number ? r[1].N : 0); if (!seen.Add($"{model} {at}")) continue;
            d.Load(new MeshObj { Name = f.name[..^4], Mesh = new Mdp(f.data).Faces, Role = Role.Prop, Model = f.name[..^4], Record = Mark, Key = key, Seat = p != null ? seat : 0, Pos = at.F, Rot = MeshObj.FromEuler(new(0, (float)way, 0)), From = at, Locked = p == null && !Free(a) }); keys.Add(key);
        }
        d.Fx = d.Fx with { Things = keys };
    }

    /// <summary>Takes away what is gone from the map and moves what was moved. all: nothing stays, for a script that another map gets.</summary>
    public static void Write(MapDoc d, Gcx g, bool all)
    {
        var there = d.All<MeshObj>().Where(m => m.Record == Mark && m.Key != null).ToDictionary(m => m.Key!); if (d.Base == null || !all && !d.Fx.Things.Any(k => !there.TryGetValue(k, out var m) || (m.Position - m.From).Length > .5)) return;
        var l = Of(g); var dead = new HashSet<Tok>(); var gone = new List<(V3? at, uint seat)>(); var moved = new List<(V3 from, V3 by)>();
        foreach (var (key, a) in l)
        {
            if (a.Class != Mission.ActorClass) continue; if (all || d.Fx.Things.Contains(key) && !there.ContainsKey(key)) { dead.Add(a.Statement); gone.Add((At(a), Seat(a))); }
            else if (there.TryGetValue(key, out var m) && m.Seat == 0 && (m.Position - m.From) is var by && by.Length > .5 && Free(a)) { moved.Add((m.From, by)); Shift(a, by); }
        }
        // the invisible body of a thing stands where the thing is
        foreach (var (_, a) in l) { if (a.Class != Mission.SolidClass) continue; if (all || gone.Exists(x => x.seat != 0 && x.seat == Seat(a) || x.at is { } p && At(a) is { } q && (p - q).Length < 60)) dead.Add(a.Statement); else if (At(a) is { } at && moved.Find(x => (x.from - at).Length < 60) is { by.Length: > .5 } mv && Free(a)) Shift(a, mv.by); }
        foreach (var b in g.Blocks().ToList()) b.RemoveAll(dead.Contains);
        void Shift(Ran a, V3 by) { double[] v = [by.X, by.Y, by.Z]; var p = a.Opt('p')!; for (int k = 0; k < 3; k++) if (v[k] != 0) p[k].Shift(v[k]); }
    }

    /// <summary>A thing on a named place takes the place along.</summary>
    public static void Sync(MapDoc d)
    {
        foreach (var m in d.All<MeshObj>().Where(m => m.Record == Mark && m.Seat != 0 && (m.Position - m.From).Length > .5).ToList())
            if (d.All<PlaceObj>().FirstOrDefault(p => p.P.Name == m.Seat) is { } p && (p.P.Pos - m.Position).Length > .5) { var q = d.Own<PlaceObj>(p.Id)!; q.P.Pos = m.Position; if (q.P.Yaw != null) q.Yaw = m.Yaw; }
    }
}
