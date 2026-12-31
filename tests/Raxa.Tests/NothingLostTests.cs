// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core;
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using Xunit;

namespace Raxa.Tests;

/// <summary>Opening and saving a stage must not change what nobody touched.</summary>
public class NothingLostTests
{
    static readonly string? Stages = Environment.GetEnvironmentVariable("RAXA_STAGES");

    /// <summary>Script with a sky whose model comes from a variable, as many stock stages have it.</summary>
    static Gcx Blank() { var b = new List<byte>(); foreach (uint v in new uint[] { 0, uint.MaxValue, 16, 16, 16, 16, 0, 2 }) b.AddRange(BitConverter.GetBytes(v)); b.AddRange([0x81, 0]); return new Gcx(b.ToArray()); }
    static StageScript Sky() { var g = Blank(); Gcl.Apply(g, "main {\n    $stage_100_name = 'my_sky'\n    command h1e8d55 -X $stage_100_name -r 0 170 0 -p 10 0 20 -s 700 700 700 -l 'my_light' -R 0 1 0\n    command h1e8d55 -m 'my_tree' -r 0 0 0 -p 0 0 0 -s 100 100 100 -l 'my_light' -R 0 0 0\n}\n"); return new StageScript(g.Write()); }

    [Fact]
    public void ModelNamedByAVariableIsKnown() { var p = Sky().Props(); Assert.Equal(2, p.Count); Assert.Equal(Hash.Str24("my_sky"), p[0].Model); Assert.True(p[0].Runs); Assert.True(Sky().Names(Hash.Str24("my_sky"))); }

    [Fact]
    public void UntouchedSceneryKeepsItsText()
    {
        var s = Sky(); var before = s.G.ToText(); var p = s.Props();
        s.SetProps(p.Select((x, i) => (i, x with { Rot = MeshObj.Euler(MeshObj.FromEuler(x.Rot)) })).ToList(), 0); Assert.Equal(before, s.G.ToText());
        s.SetProps([(1, p[1])], 0, new HashSet<int> { 0 }); Assert.Equal(before, s.G.ToText()); s.SetProps([(1, p[1])], 0); Assert.Single(s.Props());
    }

    [Fact]
    public void TurnsAreWrittenThePlainWay() { foreach (var v in new System.Numerics.Vector3[] { new(0, 170, 0), new(0, 180, 0), new(0, -90, 0), new(20, 10, 0), new(0, 0, 45) }) { var e = MeshObj.Euler(MeshObj.FromEuler(v)); Assert.True((e - v).Length() < .1f, $"{v} became {e}"); } }

    /// <summary>Needs unpacked stages of your own discs: RAXA_STAGES = folder with one folder per stage.</summary>
    [Fact]
    public void EveryStageStaysAsItWas()
    {
        if (Stages == null) return; var bad = new List<string>();
        foreach (var dir in Directory.GetDirectories(Stages))
        {
            Stage st; try { st = Stage.Open(dir); } catch (MapError) { continue; } if (st.Scripts.Count == 0) continue;
            var d = StageIo.Load(st, []); var before = st.Scripts.ToDictionary(s => s, s => new Gcx(st.Files[s]).ToText()); d.Dirty |= Part.Script | Part.Places | Part.Look;
            var o = StageIo.Apply(d, new(), []); foreach (var s in o.Scripts) if (new Gcx(o.Files[s]).ToText() != before[s]) bad.Add($"{st.Name}/{s}");
        }
        Assert.Empty(bad);
    }
}
