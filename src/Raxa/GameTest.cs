// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core;
using Raxa.Core.Formats;
using Raxa.Core.Scene;

namespace Raxa;

/// <summary>A copy of the user's own disc with the map in the place of the stage that it was built on. The disc itself is never changed.</summary>
static class GameTest
{
    public static string CopyOf(Disc d) => Settings.At($"test_{d.Id}.iso");

    /// <summary>Returns the copy to start and the stage that the map replaced.</summary>
    public static (string iso, string slot) Install(MapDoc m, Disc disc, Action<double>? progress, CancellationToken stop, bool? direct = null, string? to = null)
    {
        var slot = m.Base?.Module ?? throw new MapError("this map has no base stage"); var path = Disc.StageDir + slot + "/_zar"; var old = Zar.Read(disc.Read(path) ?? throw new MapError("the disc has no stage {0}: the base stage belongs to the other game", slot), out var tail); var st = StageIo.Apply(m, new(), []);
        if (st.Has3.Count > 0 && !st.Has3.Contains(disc.Region)) throw new MapError("the map has no files for the region of this disc ({0})", disc.Region.ToUpperInvariant()); var f = st.ForRegion(st.Has3.Count > 0 ? disc.Region : null, true); if (m.Mission != null && f.TryGetValue("scenerio.gcx", out var sc)) { var g = new Gcx(sc); if (!g.ReadOnly && Mission.OpenGoal(g)) f["scenerio.gcx"] = g.Write(); } foreach (var x in old) if (f.Remove(x.Name, out var b)) x.Data = b; foreach (var (n, b) in f) if (!n.EndsWith(".txt")) old.Add(new Member(n, b));
        var iso = to ?? CopyOf(disc); if (!File.Exists(iso)) disc.CopyTo(iso, progress, stop); var by = Exporter.Order(old.ToDictionary(m => m.Name, m => m.Data)).Select((m, i) => (m.Key, i)).ToDictionary(x => x.Key, x => x.i); Disc.Replace(iso, path, Zar.Write([.. old.OrderBy(m => by[m.Name])], tail));
        var first = Disc.StageDir + "init/_zar"; if (disc.Read(first) is { } boot) Disc.Replace(iso, first, direct ?? m.Mission != null ? Straight(boot, slot, m.Mission != null, disc) : boot);
        var free = Disc.StageDir + "frvsmenu/_zar"; if (disc.Read(free) is { } vs) Disc.Replace(iso, free, m.Mission == null ? FreeVs(vs, slot) : vs); return (iso, slot);
    }

    /// <summary>The first script of the game, with this stage in the place of the title screen.</summary>
    static byte[] Straight(byte[] boot, string slot, bool solo, Disc disc)
    {
        var l = Zar.Read(boot, out var tail); var m = l.Find(x => x.Name == "scenerio.gcx"); if (m == null) return boot; var g = new Gcx(m.Data); bool done = false; if (g.ReadOnly) return boot;
        foreach (var b in g.Blocks()) foreach (var t in b) if (t.Kind == 0x60 && t.Cmd == Load && t.Args.Count > 0 && Gcl.WriteValue(t.Args[0]) == "\"title\"") { t.Args[0] = Gcl.Parse($"print \"{slot}\"")[0].Args[0]; var o = t.Opt('r'); if (o == null) continue; o.Args = Gcl.Parse(solo ? "print \"r_main01\"" : $"print \"r_net01\" {NetSize(disc)}")[0].Args; done = true; }
        if (!done) return boot; m.Data = g.Write(); return Zar.Write(l, tail);
    }
    /// <summary>FREE VS of the title menu opens its match on this stage.</summary>
    static byte[] FreeVs(byte[] zar, string slot)
    {
        var l = Zar.Read(zar, out var tail); var m = l.Find(x => x.Name == "scenerio.gcx"); if (m == null) return zar; var g = new Gcx(m.Data); if (g.ReadOnly) return zar; var to = Gcl.Parse($"print \"{slot}\"")[0].Args[0]; int n = 0;
        foreach (var b in g.Blocks()) foreach (var t in b) if (t.Kind == 0x60 && t.Cmd == Load && t.Args.Count > 0 && Gcl.WriteValue(t.Args[0]).Trim('"') is { Length: > 2 } s && s[0] == 'n' && char.IsDigit(s[1])) { t.Args[0] = to.Clone(); n++; }
        if (n == 0) return zar; m.Data = g.Write(); return Zar.Write(l, tail);
    }

    /// <summary>Number behind r_net01 in the scripts of each version.</summary>
    static int NetSize(Disc d) => d.Game == 1 ? d.Region == "eu" ? 8159232 : 8067072 : d.Region == "eu" ? 8067072 : 7862272;
    const uint Load = 0x37C884;
}
