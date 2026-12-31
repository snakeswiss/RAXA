// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core;
using Raxa.Core.Exchange;
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using Xunit;

namespace Raxa.Tests;

public class SceneTests
{
    static readonly MapDoc First = Sample.Make(); static MapDoc Map() => First.Freeze();
    static string Counts(MapDoc d) => string.Join(" ", d.Items.GroupBy(i => i.GetType().Name).OrderBy(g => g.Key).Select(g => g.Key + g.Count())) + $" f{d.All<MeshObj>().Sum(m => m.Mesh.Count)} c{d.All<ColObj>().Sum(c => c.Faces.Count)} t{d.Textures.Count}";

    [Fact]
    public void FindsRailingsLedgesAndCorners() { var d = Map(); Assert.Contains(d.All<CatchObj>(), c => c.Kind == CatchKind.Railing); Assert.Contains(d.All<CatchObj>(), c => c.Kind == CatchKind.Ledge); Assert.NotEmpty(d.All<CornerObj>()); }

    [Fact]
    public void EverySpawnStandsOnTheFloor() { var d = Map(); var s = Solid.Of(d.All<ColObj>().SelectMany(c => c.Faces), Surface.Holds); var l = new List<(float y, int tri)>(); foreach (var p in d.All<PlaceObj>()) if (p.P.Name != Hash.Str24("camera") && PlaceNames.Find(p.P.Name, out int k, out _) && PlaceNames.IsSpawn(k)) { s.Column((float)p.P.Pos.X + .3f, (float)p.P.Pos.Z + .3f, l); Assert.True(l.Exists(q => Math.Abs(q.y - p.P.Pos.Y) < 60), $"{p.Name} {p.P.Pos}"); } }

    [Fact]
    public void UndoBringsEverythingBack()
    {
        var d = Map(); var before = Counts(d); d.Begin("a"); d.Add(new ZoneObj { Name = "x", Z = new ColZone { Id = 0x7AFC08, Half = V3.One * 500 } }); foreach (var m in d.All<MeshObj>().Take(5).ToList()) d.Remove(m.Id); var after = Counts(d); Assert.NotEqual(before, after); Assert.True(d.Undo()); Assert.Equal(before, Counts(d)); Assert.True(d.Redo()); Assert.Equal(after, Counts(d));
    }

    [Fact]
    public void ProjectKeepsTheMap() { var p = Path.GetTempFileName(); try { var d = Map(); ProjectFile.Save(d, p); var b = ProjectFile.Open(p); Assert.Equal(Counts(d), Counts(b)); Assert.Equal(d.Look, b.Look); Assert.Equal(d.Sun.Sun, b.Sun.Sun); foreach (var (x, y) in d.All<PlaceObj>().Zip(b.All<PlaceObj>())) Assert.Equal(x.P.Pos, y.P.Pos); } finally { File.Delete(p); } }

    [Theory]
    [InlineData(".glb")]
    [InlineData(".fbx")]
    [InlineData(".obj")]
    public void ModelFilesComeBackInTheSameSize(string end)
    {
        var dir = Directory.CreateTempSubdirectory("raxa").FullName; try { var d = Map(); var p = Path.Combine(dir, "m" + end); var o = new Export.Options { Collision = true, Zones = true, Places = true, Props = true }; if (end == ".obj") Export.Obj(d, o, p); else File.WriteAllBytes(p, end == ".fbx" ? Export.Fbx(d, o) : Export.Glb(d, o)); var im = Imported.Open(p); var e = StageIo.Empty("back"); im.Put(e, new()); var a = Box.Empty; foreach (var m in d.All<MeshObj>()) a.Add(m.Bounds()); var b = Box.Empty; foreach (var m in e.All<MeshObj>()) b.Add(m.Bounds()); Assert.True((a.Size - b.Size).Length < 30, $"{a.Size} became {b.Size}"); Assert.Equal(d.All<MeshObj>().Sum(m => m.Mesh.Count), e.All<MeshObj>().Sum(m => m.Mesh.Count)); } finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void ExportWithoutABaseWritesTheMapFiles() { var dir = Directory.CreateTempSubdirectory("raxa").FullName; try { var notes = new List<string>(); var made = Exporter.Run(Map(), dir, new() { Name = "my map!" }, notes); Assert.Contains(made, m => m.EndsWith(".geom")); Assert.Contains(made, m => m.EndsWith(".mdp")); Assert.Contains(made, m => m.EndsWith(".txp")); Assert.Contains(made, m => m.EndsWith(".lt2")); Assert.All(made, m => Assert.Contains("my_map", m)); } finally { Directory.Delete(dir, true); } }

    [Fact]
    public void CheckFindsAHangingSpawn() { var d = Map(); Assert.Equal(0, Checks.Run(d).Errors); var p = d.All<PlaceObj>().First(p => !p.Hidden && PlaceNames.Find(p.P.Name, out int k, out _) && PlaceNames.IsSpawn(k)); d.Begin("a"); d.Own<PlaceObj>(p.Id)!.P.Pos += new V3(0, 9000, 0); Assert.Contains(Checks.Run(d).Findings, f => f.Item == p.Id); }

    [Fact]
    public void SkyIsSeenFromInside() { var s = SkyDome.Make(1); for (int t = 0; t < s.Count; t++) Assert.True(Vector3.Dot(s.FaceNormal(t), s.P[3 * t]) < 0); }
}
