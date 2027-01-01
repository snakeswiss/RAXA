// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core;
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using Xunit;

namespace Raxa.Tests;

/// <summary>A small place with one of everything that the automatic collision has to find.</summary>
public class AutoCollideTests
{
    static readonly uint Wall = Hash.Str24("wall"), Fence = Hash.Str24("fence"), Water = Hash.Str24("water");
    sealed class Builder(Soup s)
    {
        public Builder Quad(V3 a, V3 b, V3 c, V3 d, uint tex, Draw mode = Draw.Solid) { foreach (var v in new[] { new[] { a, b, c }, [a, c, d] }) { int t = s.Add(tex, mode); var n = V3.Newell(v).Unit.F; for (int k = 0; k < 3; k++) { s.P[3 * t + k] = v[k].F; s.N[3 * t + k] = n; } } return this; }
        public Builder Block(double x0, double y0, double z0, double x1, double y1, double z1, uint tex, string leave = "")
        {
            V3 P(int i) => new((i & 1) != 0 ? x1 : x0, (i & 2) != 0 ? y1 : y0, (i & 4) != 0 ? z1 : z0); void F(char n, int a, int b, int c, int d) { if (!leave.Contains(n)) Quad(P(a), P(b), P(c), P(d), tex); }
            F('t', 2, 6, 7, 3); F('b', 0, 1, 5, 4); F('n', 4, 5, 7, 6); F('s', 1, 0, 2, 3); F('e', 5, 1, 3, 7); F('w', 0, 4, 6, 2); return this;
        }
        public Builder Round(double x, double z, double r, double y0, double y1, int n, uint tex) { V3 A(int i, double y) => new(x + r * Math.Cos(2 * Math.PI * i / n), y, z + r * Math.Sin(2 * Math.PI * i / n)); for (int i = 0; i < n; i++) { Quad(A(i, y0), A(i, y1), A(i + 1, y1), A(i + 1, y0), tex); Quad(new(x, y1, z), A(i + 1, y1), A(i + 1, y1), A(i, y1), tex); } return this; }
    }
    static MeshObj Part(MapDoc d, string name, Action<Builder> make) { var s = new Soup(); make(new Builder(s)); return d.Add(new MeshObj { Name = name, Mesh = s, Collide = ColMode.None }); }

    static MapDoc Place()
    {
        var d = StageIo.Empty("auto"); Part(d, "floor", b => b.Block(0, -300, 0, 20000, 0, 12000, Wall));
        // a wall of one sheet in the middle of the floor, seen from both sides
        Part(d, "screen", b => b.Quad(new(3000, 0, 3000), new(3000, 2500, 3000), new(3000, 2500, 6000), new(3000, 0, 6000), Wall));
        Part(d, "yard", b => b.Quad(new(6000, 0, 2000), new(6000, 2000, 2000), new(9000, 2000, 2000), new(9000, 0, 2000), Fence, Draw.Cutout)); Part(d, "barrel", b => b.Round(5000, 9000, 400, 0, 1000, 32, Wall));
        // a duct 0.7 m high through a thick block
        Part(d, "duct", b => b.Block(8000, 0, 5000, 9500, 2500, 10000, Wall).Block(10500, 0, 5000, 12000, 2500, 10000, Wall).Block(9500, 700, 5000, 10500, 2500, 10000, Wall));
        // a house 3.5 m high with a ladder
        Part(d, "house", b => b.Block(15000, 0, 4000, 19000, 3500, 9000, Wall)); Part(d, "steps of steel", b => { b.Block(14880, 0, 6000, 14950, 3500, 6060, Wall).Block(14880, 0, 6440, 14950, 3500, 6500, Wall); for (int y = 300; y < 3500; y += 300) b.Block(14890, y, 6000, 14940, y + 40, 6500, Wall); });
        Part(d, "cable", b => b.Block(0, 6000, 5980, 20000, 6040, 6040, Wall)); Part(d, "bush leaves", b => b.Quad(new(1000, 0, 1000), new(1000, 900, 1000), new(1900, 900, 1000), new(1900, 0, 1000), Fence, Draw.Cutout));
        // a railing of thin bars at the edge
        Part(d, "bars", b => { b.Block(4000, 950, 100, 8000, 1000, 150, Wall); for (int x = 4000; x <= 8000; x += 500) b.Block(x, 0, 100, x + 40, 950, 140, Wall); }); d.SetTexture(Fence, new Picture(8, 8, new byte[256]), "fence"); return d;
    }

    static readonly (MapDoc d, AutoCollide.Result r) Made = Run(); static (MapDoc, AutoCollide.Result) Run() { var d = Place(); var r = AutoCollide.Run(d); d.Begin("auto"); AutoCollide.Put(d, r, n => n); return (d, r); }
    static List<ColFace> Of(string name) => Made.r.Models.First(m => m.Name == name).Faces;

    [Fact] public void RoundThingsBecomeSimple() { Assert.InRange(Of("barrel").Count, 8, 18); Assert.True(Made.r.Simple > 0); }
    [Fact] public void FencesLetBulletsPassAndStopFromBothSides() { Assert.All(Of("yard"), f => Assert.Equal(Surface.Fence, f.Mat & 0xFFFFFF)); Assert.Equal(2, Of("yard").Count); }
    [Fact] public void ThinWallsStopFromBehindToo() => Assert.Contains(Of("screen"), f => V3.Newell(f.V).X > 0 && Of("screen").Exists(g => V3.Newell(g.V).X < 0));
    [Fact] public void CablesAndLeavesStopNobody() { Assert.Empty(Of("cable")); Assert.Empty(Of("bush leaves")); }
    [Fact] public void BarsBecomeARailing() => Assert.Contains(Made.r.Thin, f => (f.Mat & 0xFFFFFF) == Surface.Fence && f.V.Max(p => p.Y) is > 900 and < 1100);
    [Fact] public void DuctsBecomeCrawlSpaces() { var z = Assert.Single(Made.d.All<ZoneObj>(), z => ZoneKind.Key(z.Z.Id) == "zone.crawl"); Assert.InRange(z.Z.Center.X, 9800, 10200); Assert.InRange(z.Z.Half.Z * 2, 4500, 5600); Assert.InRange(z.Z.Center.Y, 240, 260); }
    [Fact] public void LaddersAreFound() { var l = Assert.Single(Made.d.All<LadderObj>()); Assert.Equal(3500, l.Height); Assert.Equal(90, l.Yaw!.Value, 1); Assert.InRange(l.Base.X, 14900, 15010); }
    [Fact] public void TheWorldEndsAtInvisibleWalls() { Assert.NotEmpty(Made.r.Barriers); Assert.All(Made.r.Barriers, f => Assert.Equal(Surface.BodyOnly, f.Mat & 0xFFFFFF)); var s = Solid.Of(Made.d.All<ColObj>().SelectMany(c => c.Faces), Surface.Holds); Assert.True(s.Blocked(new(19000, 900, 11000), new(22000, 900, 11000))); Assert.True(s.Blocked(new(2000, 900, 11000), new(2000, 900, 14000))); Assert.True(s.Blocked(new(6000, 900, 1000), new(6000, 900, -2000))); }

    [Fact]
    public void ASecondRunReplacesTheFirstAndKeepsHandWork()
    {
        var d = Made.d.Freeze(); d.Begin("by hand"); var z = d.All<ZoneObj>().First(); d.Own<ZoneObj>(z.Id)!.Name = "mine"; var own = d.Add(new ColObj { Name = "own", Faces = [new ColFace { V = [new(0, 0, 0), new(0, 100, 0), new(100, 100, 0)], Mat = Surface.Wall }] });
        int faces = d.All<ColObj>().Sum(c => c.Faces.Count), things = d.Items.Count; var r = AutoCollide.Run(d); d.Begin("again"); AutoCollide.Put(d, r, n => n); Assert.NotNull(d.Find(own.Id)); Assert.Contains(d.All<ZoneObj>(), q => q.Name == "mine"); Assert.Equal(things, d.Items.Count); Assert.Equal(faces, d.All<ColObj>().Sum(c => c.Faces.Count));
    }

    [Fact] public void NamesAreReadInSeveralLanguages() { Assert.Equal(Words.Kind.Fence, Words.Of("oldGrillage_02.png")); Assert.Equal(Words.Kind.Ladder, Words.Of("Échelle.001")); Assert.Equal(Words.Kind.Water, Words.Of("wasser")); Assert.Equal(Words.Kind.None, Words.Of("cabinet_mesh")); Assert.Equal("WOOD_A", Words.Step("wood_planks01")); }
}
