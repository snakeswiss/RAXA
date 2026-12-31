// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core;
using Raxa.Core.Formats;
using Raxa.Core.Scene;

namespace Raxa;

/// <summary>Puts a map into an unpacked copy of the user's own disc, in the place of the stage with the same module.</summary>
static class GameTest
{
    public static string? StageDir(string disc) { foreach (var p in new[] { Path.Combine(disc, "PSP_GAME", "USRDIR", "stage"), Path.Combine(disc, "USRDIR", "stage"), Path.Combine(disc, "stage") }) if (Directory.Exists(p)) return p; return null; }

    /// <summary>Returns the name of the stage it replaced. The file of the disc is kept beside it as _zar.raxa_backup.</summary>
    public static string Install(MapDoc d, string disc)
    {
        var dir = StageDir(disc) ?? throw new MapError("there is no stage folder in the unpacked disc"); var slot = d.Base?.Module ?? throw new MapError("this map has no base stage"); var at = Path.Combine(dir, slot, "_zar"); if (!File.Exists(at)) throw new MapError("the disc has no stage {0}: the base stage belongs to the other game", slot);
        var keep = at + ".raxa_backup"; if (!File.Exists(keep)) File.Copy(at, keep); var old = Zar.Read(File.ReadAllBytes(keep), out var tail); var st = StageIo.Apply(d, new(), []); string region = Region(disc); var f = st.ForRegion(st.Has3.Contains(region) ? region : st.Has3.FirstOrDefault(), true); foreach (var m in old) if (f.Remove(m.Name, out var b)) m.Data = b; foreach (var (n, b) in f) if (!n.EndsWith(".txt")) old.Add(new Member(n, b)); File.WriteAllBytes(at + ".tmp", Zar.Write(old, tail)); File.Move(at + ".tmp", at, true); return slot;
    }

    /// <summary>From the product code of the disc: ULUS, ULES, ULJM.</summary>
    static string Region(string disc)
    {
        foreach (var p in new[] { Path.Combine(disc, "PSP_GAME", "PARAM.SFO"), Path.Combine(disc, "UMD_DATA.BIN") }) if (File.Exists(p)) { var t = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(p)); if (t.Contains("ULUS")) return "us"; if (t.Contains("ULES")) return "eu"; if (t.Contains("ULJ")) return "jp"; } return "us";
    }
}
