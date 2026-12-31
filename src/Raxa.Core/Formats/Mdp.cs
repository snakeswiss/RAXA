// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Scene;

namespace Raxa.Core.Formats;

/// <summary>PSP model (.mdp) of MPO, MPO+ and Peace Walker: header, meshes of triangle strips, materials.</summary>
public sealed class Mdp
{
    public sealed class Mesh { public uint Name, Flag; public int Strips, StripOff, Vbo, Verts; public V3 Pos, Hi, Lo; }

    public readonly List<Mesh> Meshes = [];
    public uint NameHash;
    public float Scale;
    public Soup Faces = new();
    /// <summary>Mesh number of every triangle.</summary>
    public readonly List<int> MeshOf = [];

    static int Stride(uint t) => t switch
    { 1 => 18, 2 => 20, 3 => 24, 4 => 20, 9 => 16, 0xA => 18, 0xB => 22, 0xC => 18, 0xD => 20, 0xE => 24, _ => throw new FormatException($"vertex type {t:X}") };

    public static bool Is(byte[] d) => d.Length > 0x50 && d[0] == 'M' && d[1] == 'D' && d[2] == 'P' && d[3] == ' ';

    public Mdp(byte[] data)
    {
        if (!Is(data)) throw new FormatException("not an MDP model");
        var r = new Bin(data);
        int nm = r.I32(12), mo = r.I32(28);
        NameHash = r.U32(16); Scale = r.F32(32);
        int order = 0;
        for (int k = 0; k < nm; k++)
        {
            int o = mo + 0x50 * k;
            var m = new Mesh { Name = r.U32(o), Flag = r.U32(o + 4), Strips = r.I32(o + 8), StripOff = r.I32(o + 12), Vbo = r.I32(o + 16), Verts = r.I32(o + 24), Hi = r.Vec(o + 32), Lo = r.Vec(o + 48), Pos = r.Vec(o + 64) };
            Meshes.Add(m);
            uint t = m.Flag & 0xF; int st = Stride(t);
            bool rgba = t is 4 or 0xC or 0xD, small = t >= 9;
            int nrm = st - (small ? 10 : 12), col = nrm - 4, uv = rgba ? col - 4 : nrm - 4;
            var mode = (Draw)(m.Flag & 0x370);
            for (int s = 0; s < m.Strips; s++, order++)
            {
                int q = m.StripOff + 12 * s, n = r.U16(q + 2), vo = r.I32(q + 4), mat = r.I32(q + 8);
                uint tex = mat != 0 ? r.U32(mat) : 0;
                var P = new Vector3[n]; var N = new Vector3[n]; var U = new Vector2[n]; var A = new float[n];
                for (int i = 0; i < n; i++)
                {
                    int v = m.Vbo != 0 ? m.Vbo + st * r.U16(vo + 2 * i) : vo + st * i;
                    P[i] = new Vector3(r.I16(v + st - 6), r.I16(v + st - 4), r.I16(v + st - 2)) * Scale + m.Pos.F;
                    N[i] = small ? new Vector3((sbyte)r.U8(v + nrm), (sbyte)r.U8(v + nrm + 1), (sbyte)r.U8(v + nrm + 2)) / 127f : new Vector3(r.I16(v + nrm), r.I16(v + nrm + 2), r.I16(v + nrm + 4)) / 16384f;
                    U[i] = new Vector2(r.U16(v + uv), r.U16(v + uv + 2)) / 4096f;
                    A[i] = rgba ? r.U8(v + col + 3) : 255;
                }
                for (int i = 0; i + 2 < n; i++)
                {
                    if (P[i] == P[i + 1] || P[i + 1] == P[i + 2] || P[i] == P[i + 2]) continue;
                    int a = i, b = i + 1, c = i + 2;
                    var f = Vector3.Cross(P[b] - P[a], P[c] - P[a]);
                    var sum = N[a] + N[b] + N[c];
                    if (sum.LengthSquared() > 1e-6f ? Vector3.Dot(f, sum) < 0 : (i & 1) == 1) (b, c) = (c, b);
                    int x = Faces.Add(tex, mode, order);
                    Faces.Corner(x, 0, P[a], N[a], U[a], A[a]); Faces.Corner(x, 1, P[b], N[b], U[b], A[b]); Faces.Corner(x, 2, P[c], N[c], U[c], A[c]);
                    MeshOf.Add(k);
                }
            }
        }
    }
}
