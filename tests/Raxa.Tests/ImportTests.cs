// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using System.IO.Compression;
using System.Numerics;
using Raxa.Core;
using Raxa.Core.Exchange;
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using SkiaSharp;
using Xunit;

namespace Raxa.Tests;

/// <summary>Models find their pictures, whatever way they were handed over.</summary>
public sealed class ImportTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("raxa").FullName;
    public void Dispose() => Directory.Delete(_dir, true);
    string At(params string[] p) { var f = Path.Combine([_dir, .. p]); Directory.CreateDirectory(Path.GetDirectoryName(f)!); return f; }

    static Picture Plain(byte r, byte g, byte b, int w = 32, int h = 16) { var px = new byte[4 * w * h]; for (int i = 0; i < px.Length; i += 4) { px[i] = r; px[i + 1] = g; px[i + 2] = b; px[i + 3] = 255; } return new(w, h, px); }
    void Png(byte r, byte g, byte b, params string[] p) => File.WriteAllBytes(At(p), PictureFile.Png(Plain(r, g, b)));

    /// <summary>One square for each material.</summary>
    string Obj(string sub, params (string name, string map)[] m)
    {
        var f = At(sub, "map.obj"); using var w = new StreamWriter(f); w.WriteLine("mtllib map.mtl\nvt 0 0\nvt 1 0\nvt 1 1\nvt 0 1"); int v = 1;
        for (int i = 0; i < m.Length; i++, v += 4) w.WriteLine($"v {2 * i} 0 0\nv {2 * i + 1} 0 0\nv {2 * i + 1} 0 -1\nv {2 * i} 0 -1\no part{i}\nusemtl {m[i].name}\nf {v}/1 {v + 1}/2 {v + 2}/3 {v + 3}/4");
        File.WriteAllLines(Path.ChangeExtension(f, ".mtl"), m.SelectMany(x => new[] { "newmtl " + x.name, "Kd 1 1 1", x.map.Length > 0 ? "map_Kd " + x.map : "" })); return f;
    }
    static (int r, int g, int b) Colour(Imported o, string part) { var m = o.Models.Single(q => q.Name == part).Mesh; var p = o.Pictures[m.Tex[0]].Pic.Rgba; return (p[0], p[1], p[2]); }

    [Theory]
    [InlineData("texture/Wall A.png")]
    [InlineData("Wall A.png")]
    [InlineData("deep/er/wall a.PNG")]
    [InlineData("../textures/Wall A.png")]
    public void FindsPicturesOfAnotherComputer(string where)
    {
        var f = Obj("source", ("one", @"C:\Users\somebody\Desktop\Wall A.png")); Png(200, 10, 20, ["source", .. where.Split('/')]); var o = Imported.Open(f); Assert.Empty(o.Missing); Assert.Equal((200, 10, 20), Colour(o, "part0"));
    }

    [Fact]
    public void FindsPicturesInAZipBesideTheModel()
    {
        var f = Obj("m", ("one", "D:/x/a.png"), ("two", "D:/x/b.tga")); Png(1, 2, 3, "z", "texture", "a.png"); Png(4, 5, 6, "z", "texture", "b.png"); ZipFile.CreateFromDirectory(At("z", "x")[..^2], At("m", "textures.zip"));
        var o = Imported.Open(f); Assert.Empty(o.Missing); Assert.Equal((1, 2, 3), Colour(o, "part0")); Assert.Equal((4, 5, 6), Colour(o, "part1"));
    }

    [Fact]
    public void OpensOneZipWithEverything() { Obj("m", ("one", "D:/x/a.png")); Png(1, 2, 3, "m", "tex", "a.png"); var z = At("all.zip"); ZipFile.CreateFromDirectory(Path.Combine(_dir, "m"), z); var o = Imported.Open(z); Assert.Equal((1, 2, 3), Colour(o, "part0")); Assert.Equal((1, 2, 3), Colour(Imported.Open(Path.Combine(_dir, "m")), "part0")); }

    [Fact]
    public void SaysWhatIsMissingAndTakesItFromElsewhere()
    {
        var f = Obj("m", ("one", "D:/x/lost.png"), ("two", "D:/x/lost.png"), ("three", "D:/x/also.png")); Png(7, 8, 9, "far", "away", "lost.png"); var o = Imported.Open(f); Assert.Equal(["lost.png", "also.png"], o.Missing); Assert.Equal(o.Models[0].Mesh.Tex[0], o.Models[1].Mesh.Tex[0]);
        o = Imported.Open(f, null, [Path.Combine(_dir, "far")]); Assert.Equal(["also.png"], o.Missing); Assert.Equal((7, 8, 9), Colour(o, "part1"));
    }

    [Fact]
    public void KeepsPicturesOfOneNameApart()
    {
        var f = Obj("m", ("one", "E:/work/red/wall.png"), ("two", "E:/work/blue/wall.png")); Png(250, 0, 0, "m", "red", "wall.png"); Png(0, 0, 250, "m", "blue", "wall.png"); var o = Imported.Open(f); Assert.Equal((250, 0, 0), Colour(o, "part0")); Assert.Equal((0, 0, 250), Colour(o, "part1"));
    }

    [Fact]
    public void ObjRepeatAndShift()
    {
        var f = Obj("m", ("one", "-s 4 2 1 -o 0.25 0.5 0 a.png")); Png(1, 2, 3, "m", "a.png"); var o = Imported.Open(f); Assert.Empty(o.Missing); var m = o.Models[0].Mesh; for (int i = 0; i < 3 * m.Count; i++) { float u = m.P[i].X, v = -m.P[i].Z; Assert.Equal(u * 4 + .25f, m.UV[i].X, 4); Assert.Equal(1 - (v * 2 + .5f), m.UV[i].Y, 4); }
    }

    [Fact]
    public void GltfWithWebPRepeatAndSecondUv()
    {
        using var bmp = new SKBitmap(new SKImageInfo(32, 16, SKColorType.Rgba8888, SKAlphaType.Unpremul)); bmp.Erase(new SKColor(9, 90, 190)); using var web = bmp.Encode(SKEncodedImageFormat.Webp, 100);
        float[] p = [0, 0, 0, 1, 0, 0, 1, 0, -1], a = [0, 0, 0, 0, 0, 0], b = [0, 1, 1, 1, 1, 0]; var bin = p.Concat(a).Concat(b).SelectMany(BitConverter.GetBytes).ToArray(); string D(byte[] x) => "data:application/octet-stream;base64," + Convert.ToBase64String(x);
        var json = """
            {"asset":{"version":"2.0"},"extensionsUsed":["EXT_texture_webp","KHR_texture_transform"],"scene":0,"scenes":[{"nodes":[0]}],"nodes":[{"mesh":0,"name":"part"}],
            "meshes":[{"primitives":[{"attributes":{"POSITION":0,"TEXCOORD_0":1,"TEXCOORD_1":2},"material":0}]}],
            "materials":[{"name":"m","pbrMetallicRoughness":{"baseColorTexture":{"index":0,"texCoord":1,"extensions":{"KHR_texture_transform":{"offset":[0.25,0.5],"scale":[4,2]}}}}}],
            "textures":[{"extensions":{"EXT_texture_webp":{"source":0}}}],"images":[{"name":"flag","uri":"@IMG@"}],
            "buffers":[{"byteLength":@LEN@,"uri":"@BIN@"}],"bufferViews":[{"buffer":0,"byteOffset":0,"byteLength":36},{"buffer":0,"byteOffset":36,"byteLength":24},{"buffer":0,"byteOffset":60,"byteLength":24}],
            "accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3","min":[0,0,-1],"max":[1,0,0]},{"bufferView":1,"componentType":5126,"count":3,"type":"VEC2"},{"bufferView":2,"componentType":5126,"count":3,"type":"VEC2"}]}
            """.Replace("@IMG@", D(web.ToArray())).Replace("@LEN@", bin.Length.ToString(CultureInfo.InvariantCulture)).Replace("@BIN@", D(bin));
        var f = At("w.gltf"); File.WriteAllText(f, json); var o = Imported.Open(f); var m = o.Models[0].Mesh; var c = o.Pictures[m.Tex[0]]; Assert.Equal("flag", c.Name); Assert.InRange(c.Pic.Rgba[2], 180, 200);
        for (int i = 0; i < 3; i++) { float u = m.P[i].X, v = 1 + m.P[i].Z; Assert.Equal(u * 4 + .25f, m.UV[i].X, 4); Assert.Equal(v * 2 + .5f, m.UV[i].Y, 4); }
    }

    static Soup Square(float size) { var s = new Soup(); Vector3[] p = [new(0, 0, 0), new(size, 0, 0), new(size, 0, size), new(0, 0, size)]; foreach (var (a, b, c) in new[] { (0, 2, 1), (0, 3, 2) }) { int t = s.Add(1, Draw.Solid, 0); int k = 0; foreach (int i in new[] { a, b, c }) s.Corner(t, k++, p[i], Vector3.UnitY, new(p[i].X / size, p[i].Z / size)); } return s; }

    [Fact]
    public void LongFacesAreCutWithoutGaps()
    {
        var s = Square(100000).CutLong(24000); double area = 0; var edges = new Dictionary<(Vector3, Vector3), int>();
        for (int t = 0; t < s.Count; t++) for (int k = 0; k < 3; k++) { var a = s.P[3 * t + k]; var b = s.P[3 * t + (k + 1) % 3]; Assert.True(Vector3.Distance(a, b) <= 24000); if (k == 0) area += Vector3.Cross(b - a, s.P[3 * t + 2] - a).Length() / 2; edges[(a, b)] = edges.GetValueOrDefault((a, b)) + 1; }
        Assert.InRange(area, .9999e10, 1.0001e10); foreach (var (a, b) in edges.Keys) { bool rim = a.X == b.X && a.X is 0 or 100000 && a.X == b.X || a.Z == b.Z && a.Z is 0 or 100000 && a.Z == b.Z; if (!rim) Assert.True(edges.ContainsKey((b, a))); }
        for (int i = 0; i < 3 * s.Count; i++) { Assert.Equal(s.P[i].X / 100000, s.UV[i].X, 4); Assert.Equal(s.P[i].Z / 100000, s.UV[i].Y, 4); }
    }

    [Fact]
    public void WriterTakesAFaceOfAnyLength() => Assert.True(MdpWriter.Write(Square(150000), 1).Meshes > 0);
}
