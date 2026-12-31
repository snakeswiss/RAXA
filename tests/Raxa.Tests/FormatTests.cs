// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using System.Text;
using Raxa.Core;
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using Xunit;

namespace Raxa.Tests;

/// <summary>Every writer is read back by the reader of the same format. No file of a game is used.</summary>
public class FormatTests
{
    static readonly MapDoc Map = Sample.Make();

    static byte[] Noise(int n, int seed) { var b = new byte[n]; new Random(seed).NextBytes(b); return b; }

    [Fact]
    public void Archives()
    {
        var m = new List<Member> { new("level_ground01.mdp", Noise(5000, 1), 0x14000001), new("sky.lt2", Noise(33, 2), 0x14000002), new("a.txp", Noise(1, 3), 0x14000003) };
        var dar = Dar.Write(m, []); var back = Dar.Read(dar, out _); Assert.Equal(m.Select(x => x.Name), back.Select(x => x.Name)); for (int i = 0; i < 3; i++) Assert.Equal(m[i].Data, back[i].Data);
        back = Qar.Read(Qar.Write(m)); Assert.Equal(m.Select(x => x.Name), back.Select(x => x.Name)); for (int i = 0; i < 3; i++) Assert.Equal(m[i].Data, back[i].Data);
        var zar = Zar.Write(m, []); Assert.True(Zar.Is(zar)); back = Zar.Read(zar, out _); for (int i = 0; i < 3; i++) Assert.Equal(m[i].Data, back[i].Data);
    }

    [Fact]
    public void Model()
    {
        var s = new Soup(); foreach (var m in Map.All<MeshObj>().Where(m => m.Role == Role.Level)) s.AddAll(m.Mesh.Transformed(m.Matrix)); var r = MdpWriter.Write(s, Hash.Str24("level_ground01")); var back = new Mdp(r.Mdp).Faces; Assert.Equal(s.Count, back.Count); var a = s.Bounds(); var b = back.Bounds(); Assert.True((a.Lo - b.Lo).Length < 5 && (a.Hi - b.Hi).Length < 5); Assert.Equal(s.Tex.Distinct().Order(), back.Tex.Distinct().Order());
    }

    [Fact]
    public void Pictures()
    {
        var p = Patterns.Make("brick", 64); var b = Txp.Write([new Txp.Item(0x123456, p, 4), new Txp.Item(0x654321, Patterns.Make("fence", 128), 8)]); Assert.True(Txp.Is(b)); var r = Txp.Read(b); Assert.Equal(2, r.Count); var q = r[0x123456]; Assert.Equal((64, 64), (q.W, q.H)); double e = 0; for (int i = 0; i < p.Rgba.Length; i++) e += Math.Abs(p.Rgba[i] - q.Rgba[i]); Assert.True(e / p.Rgba.Length < 8, "the colours moved too far: " + e / p.Rgba.Length); Assert.True(r[0x654321].HasHoles);
    }

    [Fact]
    public void Lights()
    {
        var l = Map.Lights(); var b = LightSet.Read(l.Write()); Assert.Equal(l.Lights.Count, b.Lights.Count); Assert.Equal(l.Sun, b.Sun); Assert.Equal(l.Ambient, b.Ambient); foreach (var k in Enum.GetValues<LightKind>()) Assert.Equal(l.Lights.Count(x => x.Kind == k), b.Lights.Count(x => x.Kind == k)); var p = new Vector3(6000, 0, 1000); Assert.True((l.At(p, Vector3.UnitY) - b.At(p, Vector3.UnitY)).Length() < 1);
    }

    [Fact]
    public void Collision()
    {
        var g = StageIo.BuildGeom(Map, new()); var b = new Geom(g); int f = Map.All<ColObj>().Sum(c => c.Faces.Count); Assert.InRange(b.Faces.Count, f * 9 / 10, f * 2); Assert.True(b.Zones.Count >= Map.All<ZoneObj>().Count()); Assert.Equal(Map.All<CornerObj>().Count(), b.Corners.Count); Assert.Equal(Map.All<PlaceObj>().Count(), b.Places.Count);
    }

    [Fact]
    public void Script()
    {
        const string text = "082bc9{h1e8d55 | -m[h123456] -r[0 90 0] -p[100 -200 300] -s[100 100 100] .}"; var l = Gcx.ParseLines(text); Assert.Single(l); Assert.ThrowsAny<FormatException>(() => Gcx.ParseLines("082bc9{h1e8d55 | -m["));
    }

    [Fact]
    public void DiscImage()
    {
        var dir = Directory.CreateTempSubdirectory("raxa").FullName;
        try
        {
            var iso = Path.Combine(dir, "a.iso"); var zar = Zar.Write([new("data.cnf", Encoding.ASCII.GetBytes("x")), new("scenerio.gcx", Noise(100, 4))], []); File.WriteAllBytes(iso, Iso.Make(new() { ["PSP_GAME/PARAM.SFO"] = Iso.Sfo("ULUS10290"), ["PSP_GAME/USRDIR/stage/n01kai/_zar"] = zar, ["PSP_GAME/USRDIR/stage/n02kai/_zar"] = Noise(5000, 5) }));
            using (var d = new Disc(iso)) { Assert.Equal((2, "us", "ULUS10290"), (d.Game, d.Region, d.Id)); Assert.Equal(["n01kai", "n02kai"], d.Stages()); Assert.Equal(zar, d.Read("PSP_GAME/USRDIR/stage/n01kai/_zar")); d.CopyTo(iso + "2"); }
            // a longer file moves to the end, a second one reuses that place, the others stay
            foreach (int n in new[] { 9000, 20000, 300 }) { var b = Noise(n, n); Disc.Replace(iso + "2", Disc.StageDir + "n01kai/_zar", b); using var d = new Disc(iso + "2"); Assert.Equal(b, d.Read(Disc.StageDir + "n01kai/_zar")); Assert.Equal(Noise(5000, 5), d.Read(Disc.StageDir + "n02kai/_zar")); }
            Assert.Throws<MapError>(() => { File.WriteAllBytes(iso, Iso.Make(new() { ["PSP_GAME/PARAM.SFO"] = Iso.Sfo("ULUS99999") })); new Disc(iso).Dispose(); });
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact] public void OldDisc()
    {
        var dir = Directory.CreateTempSubdirectory("raxa").FullName;
        try
        {
            // directory of one stage at sector 1: a plain file, then a list of loaded ones
            var d = new byte[2048 * 5]; void I(int at, int v) => BitConverter.TryWriteBytes(d.AsSpan(at), v); void Entry(int at, int word, char mode, int kind, int v) { BitConverter.TryWriteBytes(d.AsSpan(at), (ushort)word); d[at + 2] = (byte)mode; d[at + 3] = (byte)kind; I(at + 4, v); }
            I(0, 12); Encoding.ASCII.GetBytes("s01a").CopyTo(d, 4); I(12, 1); d[2048 + 2] = 4;
            Entry(2052, 0x1111, 'r', 'h', 100); Entry(2060, 0x2222, 'c', 'k', 0); Entry(2068, 0x3333, 'c', 'p', 40); Entry(2076, 0, 'c', 0xFF, 90);
            Noise(100, 1).CopyTo(d, 4096); Noise(90, 2).CopyTo(d, 6144); var iso = Path.Combine(dir, "old.bin"); File.WriteAllBytes(iso, Iso.Make(new() { ["MGS/STAGE.DIR"] = d }));
            using (var x = Ps1Disc.Open(iso)) { Assert.NotNull(x); Assert.Equal(["s01a"], x.Stages); var l = x.Files("s01a"); Assert.Equal(["h1111.hzm", "h2222.kmd", "h3333.pcx"], l.Select(m => m.Name)); Assert.Equal(Noise(100, 1), l[0].Data); Assert.Equal(Noise(90, 2)[..40], l[1].Data); Assert.Equal(Noise(90, 2)[40..], l[2].Data); }
            File.WriteAllBytes(iso, Noise(60000, 3)); Assert.Null(Ps1Disc.Open(iso));
        }
        finally { Directory.Delete(dir, true); }
    }
}
