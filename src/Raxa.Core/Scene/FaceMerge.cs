// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>
/// Fewer collision faces for the same surface: neighbours in one plane with the same material become one quad or triangle, a face inside
/// another one is left out.
/// </summary>
public static class FaceMerge
{
    readonly record struct I3(int X, int Y, int Z) { public V3 V => new(X, Y, Z); }
    sealed class Poly { public List<I3> P = []; public V3 N; public uint Mat, Hash; public int Id; }

    static bool Convex(V3[] v)
    {
        var a = V3.Newell(v); double L = a.Length; var n = a / L; var c = v.Aggregate(V3.Zero, (s, p) => s + p) / v.Length;
        if (v.Any(p => Math.Abs((p - c).Dot(n)) > 1)) return false;
        for (int i = 0; i < v.Length; i++) if ((v[(i + 1) % v.Length] - v[i]).Cross(v[(i + 2) % v.Length] - v[(i + 1) % v.Length]).Dot(n) < -1e-3 * L) return false;
        return true;
    }

    public static List<ColFace> Run(IEnumerable<ColFace> faces, double maxExtent = 30000, double tol = .5)
    {
        var all = new Dictionary<int, Poly>(); int id = 0;
        void Put(List<I3> p, uint mat, uint hash)
        {
            var n = V3.Newell(p.ConvertAll(q => q.V)); if (n.Length < 1) return;
            all[id] = new Poly { P = p, N = n.Unit, Mat = mat, Hash = hash, Id = id }; id++;
        }
        foreach (var f in faces)
        {
            var v = f.V.Select(p => new I3((int)Math.Round(p.X), (int)Math.Round(p.Y), (int)Math.Round(p.Z))).ToList();
            v = v.Where((p, i) => p != v[(i + v.Count - 1) % v.Count]).ToList(); if (v.Count < 3) continue;
            if (v.Count == 4 && V3.Newell(v.ConvertAll(q => q.V)).Length >= 1 && !Convex([.. v.Select(q => q.V)])) { Put([v[0], v[1], v[2]], f.Mat, f.Hash); Put([v[0], v[2], v[3]], f.Mat, f.Hash); }
            else Put(v, f.Mat, f.Hash);
        }
        var edges = new Dictionary<(I3, I3), HashSet<int>>();
        void Add(Poly p) { for (int i = 0; i < p.P.Count; i++) { var k = (p.P[i], p.P[(i + 1) % p.P.Count]); if (!edges.TryGetValue(k, out var s)) edges[k] = s = []; s.Add(p.Id); } }
        void Drop(Poly p) { for (int i = 0; i < p.P.Count; i++) edges[(p.P[i], p.P[(i + 1) % p.P.Count])].Remove(p.Id); }
        foreach (var p in all.Values) Add(p);
        var todo = new Stack<int>(all.Keys.OrderBy(k => k));
        while (todo.TryPop(out var k))
        {
            if (!all.TryGetValue(k, out var p)) continue;
            for (bool again = true; again;)
            {
                again = false;
                for (int i = 0; i < p.P.Count && !again; i++)
                {
                    var (a, b) = (p.P[i], p.P[(i + 1) % p.P.Count]); if (!edges.TryGetValue((b, a), out var near)) continue;
                    foreach (var q in near.OrderBy(x => x))
                    {
                        if (q == k) continue; var o = all[q]; if (o.Mat != p.Mat || o.Hash != p.Hash || o.N.Dot(p.N) < .999999) continue;
                        var u = Union(p.P, o.P, a, b, p.N, tol); if (u == null) continue;
                        var bx = Box.Empty; foreach (var c in u) bx.Add(c.V); if (bx.Size.MaxPart > maxExtent) continue;
                        Drop(p); Drop(o); all.Remove(q); p.P = u; Add(p); again = true; break;
                    }
                }
            }
        }
        // faces inside another one of their plane
        var gone = new HashSet<int>();
        foreach (var g in all.Values.GroupBy(p => (p.Mat, p.Hash, Math.Round(p.N.X * 50), Math.Round(p.N.Y * 50), Math.Round(p.N.Z * 50), Math.Round(p.N.Dot(p.P[0].V) / 4))))
        {
            var l = g.Select(p => { var v = p.P.ConvertAll(c => c.V); var b = Box.Empty; v.ForEach(b.Add); return (p, v, b, a: V3.Newell(v).Length); }).OrderByDescending(x => x.a).ToList(); if (l.Count < 2) continue;
            for (int j = 1; j < l.Count; j++)
                for (int i = 0; i < j; i++)
                {
                    var (A, B) = (l[i], l[j]); if (gone.Contains(A.p.Id) || A.b.Lo.X > B.b.Lo.X + 1 || A.b.Lo.Y > B.b.Lo.Y + 1 || A.b.Lo.Z > B.b.Lo.Z + 1 || A.b.Hi.X < B.b.Hi.X - 1 || A.b.Hi.Y < B.b.Hi.Y - 1 || A.b.Hi.Z < B.b.Hi.Z - 1) continue;
                    if (Inside(B.v, A.v, A.p.N)) { gone.Add(B.p.Id); break; }
                }
        }
        return all.Values.Where(p => !gone.Contains(p.Id)).OrderBy(p => p.Id).Select(p => new ColFace { V = [.. p.P.Select(c => c.V)], Mat = p.Mat, Hash = p.Hash }).ToList();
    }

    static List<I3>? Union(List<I3> p, List<I3> q, I3 a, I3 b, V3 n, double tol)
    {
        if (q.Any(c => Math.Abs((c.V - a.V).Dot(n)) > 1)) return null;
        int i = p.IndexOf(a), j = q.IndexOf(b); var u = new List<I3>(); u.AddRange(p.Skip(i + 1)); u.AddRange(p.Take(i + 1)); u.AddRange(q.Skip(j).Concat(q.Take(j)).Skip(2));
        if (u.Distinct().Count() != u.Count) return null;
        for (int k = 0; k < u.Count && u.Count > 3;)
        {
            var x = u[(k + u.Count - 1) % u.Count].V; var y = u[k].V; var z = u[(k + 1) % u.Count].V; var d = z - x; double L = d.Length, c = (y - x).Cross(z - y).Dot(n);
            if (L > 0 && (y - x).Cross(d).Length / L < tol / 4 && (y - x).Dot(z - y) > 0) { u.RemoveAt(k); k = 0; continue; }
            if (c < 0) return null; k++;
        }
        return u.Count <= 4 ? u : null;
    }

    static bool Inside(List<V3> v, List<V3> w, V3 n)
    {
        if (v.Any(p => Math.Abs((p - w[0]).Dot(n)) > .5)) return false;
        for (int i = 0; i < w.Count; i++) { var e = w[(i + 1) % w.Count] - w[i]; foreach (var p in v) if (e.Cross(p - w[i]).Dot(n) < -.5 * e.Length) return false; }
        return true;
    }
}
