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
    public static (string iso, string slot) Install(MapDoc m, Disc disc, Action<double>? progress, CancellationToken stop)
    {
        var slot = m.Base?.Module ?? throw new MapError("this map has no base stage"); var path = Disc.StageDir + slot + "/_zar"; var old = Zar.Read(disc.Read(path) ?? throw new MapError("the disc has no stage {0}: the base stage belongs to the other game", slot), out var tail); var st = StageIo.Apply(m, new(), []);
        if (st.Has3.Count > 0 && !st.Has3.Contains(disc.Region)) throw new MapError("the map has no files for the region of this disc ({0})", disc.Region.ToUpperInvariant()); var f = st.ForRegion(st.Has3.Count > 0 ? disc.Region : null, true); foreach (var x in old) if (f.Remove(x.Name, out var b)) x.Data = b; foreach (var (n, b) in f) if (!n.EndsWith(".txt")) old.Add(new Member(n, b));
        var iso = CopyOf(disc); if (!File.Exists(iso)) disc.CopyTo(iso, progress, stop); Disc.Replace(iso, path, Zar.Write(old, tail)); return (iso, slot);
    }
}
