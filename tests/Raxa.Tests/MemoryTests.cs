// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Scene;
using Xunit;

namespace Raxa.Tests;

public class MemoryTests
{
    [Fact]
    public void GradesFollowTheFreeRoom()
    {
        Memory M(int used, bool solo) => new() { Heap = solo ? Memory.PlusSolo : Memory.PlusVersus, Game = used, Solo = solo };
        Assert.Equal(Grade.Good, M(5_800_000, false).Grade); Assert.Equal(Grade.Warning, M(6_000_000, false).Grade); Assert.Equal(Grade.Error, M(6_200_000, false).Grade); Assert.Equal(Grade.Good, M(8_500_000, true).Grade); Assert.Equal(Grade.Error, M(9_000_000, true).Grade);
    }

    [Fact]
    public void EveryFileCounts()
    {
        var a = new Stage(); a.Files["scenerio.gcx_us"] = new byte[1000]; a.Files["scenerio.gcx_jp"] = new byte[5000]; a.Files["n01kai.geom"] = new byte[20000]; a.Files["n01kai.rlc_us"] = new byte[1];
        var m = Memory.Of(a, 2, false); Assert.Equal(20000, m.Collision); Assert.Equal(5000, m.Script); Assert.Equal(4000, m.Regions.First(r => r.Region == "us").Free - m.Free); Assert.True(m.Measured);
    }

    [Fact]
    public void StrayFilesStayOut()
    {
        var a = new Stage { Dar = [] }; foreach (var n in new[] { "scenerio.gcx_us", "scenerio.gcx_us.bak", "n01kai.geom", "readme.md", "n01kai.rlc_jp" }) a.Files[n] = new byte[4];
        Assert.Equal(["n01kai.geom", "n01kai.rlc_jp", "scenerio.gcx_us"], a.ForRegion(null, false).Keys.Where(k => !k.StartsWith("cache")).Order());
    }
}
