// SPDX-License-Identifier: GPL-2.0-or-later
using System.IO.Compression;
using System.Numerics;
using System.Text;
using Raxa.Core.Formats;
using Raxa.Core.Scene;

namespace Raxa.Core.Exchange;

/// <summary>Binary FBX 7.4: models, materials and pictures, 100 units = 1 m.</summary>
static class FbxWriter
{
    sealed class N(string name, params object[] p) { public string Name = name; public object[] P = p; public List<N> C = []; public N Add(params N[] n) { C.AddRange(n); return this; } }

    static N P70(params (string n, string t, string t2, string f, object[] v)[] p) { var n = new N("Properties70"); foreach (var (a, b, c, d, v) in p) n.C.Add(new N("P", [a, b, c, d, .. v])); return n; }
    static (string, string, string, string, object[]) I(string n, int v) => (n, "int", "Integer", "", [v]);
    static (string, string, string, string, object[]) D(string n, double v) => (n, "double", "Number", "", [v]);
    static (string, string, string, string, object[]) V(string n, string t, Vector3 v) => (n, t, "", "A", [(double)v.X, (double)v.Y, (double)v.Z]);
    static string Named(string n, string cls) => n + "\0\x01" + cls;

    public static byte[] Write(MapDoc d, Export.Options o)
    {
        long id = 1000000; var objects = new N("Objects"); var con = new N("Connections"); var mats = new Dictionary<string, long>(); int geo = 0, mod = 0, tex = 0; void Link(long a, long b, string? prop = null) => con.C.Add(prop == null ? new N("C", "OO", a, b) : new N("C", "OP", a, b, prop));
        long Mat(string name, uint code)
        {
            if (mats.TryGetValue(name, out var m)) return m; m = mats[name] = id++; objects.C.Add(new N("Material", m, Named(name, "Material"), "").Add(new N("Version", 102), new N("ShadingModel", "lambert"), new N("MultiLayer", 0), P70(V("DiffuseColor", "Color", Vector3.One), D("DiffuseFactor", 1))));
            if (d.Textures.TryGetValue(code, out var e))
            {
                long v = id++, t = id++; tex++; var f = $"x{code:x6}.png"; objects.C.Add(new N("Video", v, Named(f, "Video"), "Clip").Add(new N("Type", "Clip"), P70(("Path", "KString", "XRefUrl", "", [f])), new N("UseMipMap", 0), new N("Filename", f), new N("RelativeFilename", f), new N("Content", PictureFile.Png(e.Pic))));
                objects.C.Add(new N("Texture", t, Named(f, "Texture"), "").Add(new N("Type", "TextureVideoClip"), new N("Version", 202), new N("TextureName", Named(f, "Texture")), new N("Media", Named(f, "Video")), new N("FileName", f), new N("RelativeFilename", f), P70(("UseMaterial", "bool", "", "", [1])))); Link(v, t); Link(t, m, "DiffuseColor");
            }
            return m;
        }
        foreach (var m in d.All<MeshObj>())
        {
            if (m.Mesh.Count == 0 || !(m.Role is Role.Level or Role.Guide ? o.Models : o.Props)) continue; var s = m.Mesh; long g = id++, mo = id++; geo++; mod++;
            var at = new Dictionary<Vector3, int>(); var vert = new List<double>(); var idx = new int[3 * s.Count]; var nrm = new double[9 * s.Count]; var uv = new double[6 * s.Count]; var uvi = new int[3 * s.Count]; var mi = new int[s.Count]; var own = new List<string>();
            for (int t = 0; t < s.Count; t++)
            {
                var name = Export.MatName(s.Tex[t], s.Mode[t]); int k = own.IndexOf(name); if (k < 0) { k = own.Count; own.Add(name); } mi[t] = k;
                for (int c = 0; c < 3; c++) { int q = 3 * t + c; var p = s.P[q] / 10; if (!at.TryGetValue(p, out int i)) { at[p] = i = at.Count; vert.Add(p.X); vert.Add(p.Y); vert.Add(p.Z); } idx[q] = c == 2 ? ~i : i; nrm[3 * q] = s.N[q].X; nrm[3 * q + 1] = s.N[q].Y; nrm[3 * q + 2] = s.N[q].Z; uv[2 * q] = s.UV[q].X; uv[2 * q + 1] = 1 - s.UV[q].Y; uvi[q] = q; }
            }
            N Layer(string t) => new N("LayerElement").Add(new N("Type", t), new N("TypedIndex", 0));
            objects.C.Add(new N("Geometry", g, Named(m.Name, "Geometry"), "Mesh").Add(new N("GeometryVersion", 124), new N("Vertices", vert.ToArray()), new N("PolygonVertexIndex", idx),
                new N("LayerElementNormal", 0).Add(new N("Version", 101), new N("Name", ""), new N("MappingInformationType", "ByPolygonVertex"), new N("ReferenceInformationType", "Direct"), new N("Normals", nrm)),
                new N("LayerElementUV", 0).Add(new N("Version", 101), new N("Name", "UVMap"), new N("MappingInformationType", "ByPolygonVertex"), new N("ReferenceInformationType", "IndexToDirect"), new N("UV", uv), new N("UVIndex", uvi)),
                new N("LayerElementMaterial", 0).Add(new N("Version", 101), new N("Name", ""), new N("MappingInformationType", "ByPolygon"), new N("ReferenceInformationType", "IndexToDirect"), new N("Materials", mi)),
                new N("Layer", 0).Add(new N("Version", 100), Layer("LayerElementNormal"), Layer("LayerElementUV"), Layer("LayerElementMaterial"))));
            objects.C.Add(new N("Model", mo, Named(m.Name, "Model"), "Mesh").Add(new N("Version", 232), P70(V("Lcl Translation", "Lcl Translation", m.Pos / 10), V("Lcl Rotation", "Lcl Rotation", MeshObj.Euler(m.Rot)), V("Lcl Scaling", "Lcl Scaling", m.Scale), I("DefaultAttributeIndex", 0)), new N("Shading", true), new N("Culling", "CullingOff")));
            Link(mo, 0); Link(g, mo); foreach (var n in own) Link(Mat(n, uint.Parse(n.AsSpan(1, 6), System.Globalization.NumberStyles.HexNumber)), mo);
        }
        N Def(string t, int n) => new N("ObjectType", t).Add(new N("Count", n)); int total = 1 + geo + mod + mats.Count + 2 * tex;
        N[] top =
        [
            new N("FBXHeaderExtension").Add(new N("FBXHeaderVersion", 1003), new N("FBXVersion", 7400), new N("Creator", "RAXA")),
            new N("GlobalSettings").Add(new N("Version", 1000), P70(I("UpAxis", 1), I("UpAxisSign", 1), I("FrontAxis", 2), I("FrontAxisSign", 1), I("CoordAxis", 0), I("CoordAxisSign", 1), D("UnitScaleFactor", 1), D("OriginalUnitScaleFactor", 1))),
            new N("Documents").Add(new N("Count", 1), new N("Document", 999L, "", "Scene").Add(new N("RootNode", 0L))), new N("References"),
            new N("Definitions").Add(new N("Version", 100), new N("Count", total), Def("GlobalSettings", 1), Def("Geometry", geo), Def("Model", mod), Def("Material", mats.Count), Def("Texture", tex), Def("Video", tex)), objects, con,
        ];
        var w = new Buf(); w.Add(Encoding.ASCII.GetBytes("Kaydara FBX Binary  ")).Add([0, 0x1A, 0]).I32(7400); foreach (var n in top) Node(w, n); w.Zero(13);
        // the foot that readers of this format expect
        w.Add([0xFA, 0xBC, 0xAB, 0x09, 0xD0, 0xC8, 0xD4, 0x66, 0xB1, 0x76, 0xFB, 0x83, 0x1C, 0xF7, 0x26, 0x7E]).Zero(4); w.Zero((16 - w.Length % 16) % 16); w.I32(7400).Zero(120).Add([0xF8, 0x5A, 0x8C, 0x6A, 0xDE, 0xF5, 0xD9, 0x7E, 0xEC, 0xE9, 0x0C, 0xE3, 0x75, 0x8F, 0x29, 0x0B]); return w.ToArray();
    }

    static void Node(Buf w, N n)
    {
        int at = w.Length; w.I32(0).I32(n.P.Length).I32(0).U8(n.Name.Length).Add(Encoding.ASCII.GetBytes(n.Name)); int p0 = w.Length; foreach (var p in n.P) Prop(w, p); w.Set32(at + 8, w.Length - p0); if (n.C.Count > 0) { foreach (var c in n.C) Node(w, c); w.Zero(13); } w.Set32(at, w.Length);
    }

    static void Prop(Buf w, object p)
    {
        void Arr(char t, int n, byte[] raw) { w.U8(t).I32(n); if (raw.Length < 128) { w.I32(0).I32(raw.Length).Add(raw); return; } var m = new MemoryStream(); using (var z = new ZLibStream(m, CompressionLevel.Optimal, true)) z.Write(raw); w.I32(1).I32((int)m.Length).Add(m.ToArray()); }
        switch (p)
        {
            case int i: w.U8('I').I32(i); break; case long l: w.U8('L').U64((ulong)l); break; case bool b: w.U8('C').U8(b ? 1 : 0); break; case double d: w.U8('D').U64(BitConverter.DoubleToUInt64Bits(d)); break;
            case string s: var u = Encoding.UTF8.GetBytes(s); w.U8('S').I32(u.Length).Add(u); break; case byte[] r: w.U8('R').I32(r.Length).Add(r); break;
            case double[] a: { var raw = new byte[8 * a.Length]; Buffer.BlockCopy(a, 0, raw, 0, raw.Length); Arr('d', a.Length, raw); break; } case int[] a: { var raw = new byte[4 * a.Length]; Buffer.BlockCopy(a, 0, raw, 0, raw.Length); Arr('i', a.Length, raw); break; }
        }
    }
}
