// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>Triangles in a box tree: rays, floors under a point.</summary>
public sealed class Solid
{
    struct Node { public Vector3 Lo, Hi; public int A, B; }      // leaf: B < 0, triangles A .. A + ~B
    readonly Vector3[] _p, _e1, _e2; public readonly Vector3[] N; public readonly int[] Ref; readonly Node[] _n; int _used;
    public int Count => Ref.Length;

    public Solid(IReadOnlyList<(Vector3 a, Vector3 b, Vector3 c, int r)> t)
    {
        int n = t.Count; var ix = new int[n]; var mid = new Vector3[n]; for (int i = 0; i < n; i++) { ix[i] = i; mid[i] = (t[i].a + t[i].b + t[i].c) / 3; }
        _n = new Node[Math.Max(1, 2 * n)]; _used = 1; if (n > 0) Split(0, 0, n); else _n[0] = new Node { Lo = new(1), Hi = new(-1), B = ~0 };
        _p = new Vector3[n]; _e1 = new Vector3[n]; _e2 = new Vector3[n]; N = new Vector3[n]; Ref = new int[n];
        for (int i = 0; i < n; i++) { var (a, b, c, r) = t[ix[i]]; _p[i] = a; _e1[i] = b - a; _e2[i] = c - a; var m = Vector3.Cross(b - a, c - a); N[i] = m.LengthSquared() > 1e-12f ? Vector3.Normalize(m) : Vector3.UnitY; Ref[i] = r; }

        void Split(int k, int s, int e)
        {
            var lo = new Vector3(float.MaxValue); var hi = -lo; var ml = lo; var mh = hi;
            for (int i = s; i < e; i++) { var (a, b, c, _) = t[ix[i]]; lo = Vector3.Min(lo, Vector3.Min(a, Vector3.Min(b, c))); hi = Vector3.Max(hi, Vector3.Max(a, Vector3.Max(b, c))); ml = Vector3.Min(ml, mid[ix[i]]); mh = Vector3.Max(mh, mid[ix[i]]); }
            var d = mh - ml; float w = MathF.Max(d.X, MathF.Max(d.Y, d.Z)); if (e - s <= 4 || w <= 0) { _n[k] = new Node { Lo = lo, Hi = hi, A = s, B = ~(e - s) }; return; }
            int ax = d.X == w ? 0 : d.Y == w ? 1 : 2; Array.Sort(ix, s, e - s, Comparer<int>.Create((x, y) => mid[x][ax].CompareTo(mid[y][ax]))); int l = _used; _used += 2; int m = (s + e) / 2; _n[k] = new Node { Lo = lo, Hi = hi, A = l, B = l + 1 }; Split(l, s, m); Split(l + 1, m, e);
        }
    }

    public static Solid Of(IEnumerable<ColFace> faces, Func<uint, bool>? keep = null)
    {
        var l = new List<(Vector3, Vector3, Vector3, int)>(); int i = -1;
        foreach (var f in faces) { i++; if (keep != null && !keep(f.Mat)) continue; for (int k = 1; k + 1 < f.V.Length; k++) l.Add((f.V[0].F, f.V[k].F, f.V[k + 1].F, i)); }
        return new(l);
    }
    public static Solid Of(Soup s) { var l = new List<(Vector3, Vector3, Vector3, int)>(s.Count); for (int t = 0; t < s.Count; t++) l.Add((s.P[3 * t], s.P[3 * t + 1], s.P[3 * t + 2], t)); return new(l); }

    static bool HitBox(in Node n, Vector3 o, Vector3 inv, float max) { var a = (n.Lo - o) * inv; var b = (n.Hi - o) * inv; var lo = Vector3.Min(a, b); var hi = Vector3.Max(a, b); return MathF.Max(MathF.Max(lo.X, lo.Y), MathF.Max(lo.Z, 0)) <= MathF.Min(MathF.Min(hi.X, hi.Y), MathF.Min(hi.Z, max)); }
    static Vector3 Inv(Vector3 d) { static float I(float x) => MathF.Abs(x) < 1e-9f ? 1e9f : 1 / x; return new(I(d.X), I(d.Y), I(d.Z)); }

    float Tri(int i, Vector3 o, Vector3 d)
    {
        var p = Vector3.Cross(d, _e2[i]); float det = Vector3.Dot(_e1[i], p); if (MathF.Abs(det) < 1e-7f) return -1; float f = 1 / det; var s = o - _p[i]; float u = Vector3.Dot(s, p) * f; if (u is < -1e-5f or > 1.00001f) return -1;
        var q = Vector3.Cross(s, _e1[i]); float v = Vector3.Dot(d, q) * f; if (v < -1e-5f || u + v > 1.00001f) return -1; return Vector3.Dot(_e2[i], q) * f;
    }

    /// <summary>First hit from o along d (t in lengths of d). side: 1 = only faces that look towards the ray.</summary>
    public bool Cast(Vector3 o, Vector3 d, float max, out float t, out int tri, int side = 0, Func<int, bool>? ok = null)
    {
        t = max; tri = -1; if (Count == 0) return false; var inv = Inv(d); Span<int> st = stackalloc int[64]; int sp = 0; st[sp++] = 0;
        while (sp > 0)
        {
            ref readonly var n = ref _n[st[--sp]]; if (!HitBox(n, o, inv, t)) continue; if (n.B >= 0) { if (sp < 62) { st[sp++] = n.A; st[sp++] = n.B; } continue; }
            for (int i = n.A, e = n.A + ~n.B; i < e; i++) { if (side == 1 && Vector3.Dot(N[i], d) >= 0) continue; float h = Tri(i, o, d); if (h >= 0 && h < t && (ok == null || ok(i))) { t = h; tri = i; } }
        }
        return tri >= 0;
    }
    /// <summary>Something stands between two points.</summary>
    public bool Blocked(Vector3 a, Vector3 b, int side = 0) => Cast(a, b - a, 1, out _, out _, side);

    /// <summary>Every surface over or under a point, heights from the top down.</summary>
    public void Column(float x, float z, List<(float y, int tri)> o)
    {
        o.Clear(); if (Count == 0) return; var from = new Vector3(x, _n[0].Hi.Y + 10, z); var d = -Vector3.UnitY; float max = _n[0].Hi.Y - _n[0].Lo.Y + 20; var inv = Inv(d); Span<int> st = stackalloc int[64]; int sp = 0; st[sp++] = 0;
        while (sp > 0)
        {
            ref readonly var n = ref _n[st[--sp]]; if (x < n.Lo.X || x > n.Hi.X || z < n.Lo.Z || z > n.Hi.Z) continue; if (n.B >= 0) { if (sp < 62) { st[sp++] = n.A; st[sp++] = n.B; } continue; }
            for (int i = n.A, e = n.A + ~n.B; i < e; i++) { if (MathF.Abs(N[i].Y) < .01f) continue; float h = Tri(i, from, d); if (h >= 0 && h <= max) o.Add((from.Y - h, i)); }
        }
        o.Sort((a, b) => b.y.CompareTo(a.y));
    }
}
