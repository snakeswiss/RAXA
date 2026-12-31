// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;

namespace Raxa.Render;

/// <summary>Lines of a fixed width in pixels, and flat coloured triangles, collected for one frame or kept.</summary>
sealed class Lines : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct LV { public Vector3 A, B; public float Side, End, Width; public uint C; }
    [StructLayout(LayoutKind.Sequential)] struct TV { public Vector3 P; public uint C; }
    readonly List<LV> _l = []; readonly List<TV> _t = []; int _lb, _la, _tb, _ta, _nl, _nt; bool _dirty = true;
    public bool Empty => _l.Count + _t.Count == 0;
    public void Clear() { _l.Clear(); _t.Clear(); _dirty = true; }
    public static uint Rgba(float r, float g, float b, float a = 1) => (uint)(Math.Clamp(r, 0, 1) * 255) | (uint)(Math.Clamp(g, 0, 1) * 255) << 8 | (uint)(Math.Clamp(b, 0, 1) * 255) << 16 | (uint)(Math.Clamp(a, 0, 1) * 255) << 24;
    public static uint Rgba(Vector4 c) => Rgba(c.X, c.Y, c.Z, c.W);

    public void Line(Vector3 a, Vector3 b, uint c, float w = 1.5f) { _dirty = true; foreach (var (s, e) in Q) _l.Add(new LV { A = a, B = b, Side = s, End = e, Width = w, C = c }); }
    static readonly (float, float)[] Q = [(-1, 0), (1, 0), (1, 1), (-1, 0), (1, 1), (-1, 1)];
    public void Tri(Vector3 a, Vector3 b, Vector3 c, uint col) { _dirty = true; _t.Add(new TV { P = a, C = col }); _t.Add(new TV { P = b, C = col }); _t.Add(new TV { P = c, C = col }); }
    public void Tri(Vector3 a, Vector3 b, Vector3 c, uint ca, uint cb, uint cc) { _dirty = true; _t.Add(new TV { P = a, C = ca }); _t.Add(new TV { P = b, C = cb }); _t.Add(new TV { P = c, C = cc }); }
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, uint col) { Tri(a, b, c, col); Tri(a, c, d, col); }
    public void Loop(ReadOnlySpan<Vector3> p, uint c, float w = 1.5f) { for (int i = 0; i < p.Length; i++) Line(p[i], p[(i + 1) % p.Length], c, w); }
    public void Box(Vector3 m, Vector3 h, float yaw, uint edge, uint fill, float w = 1.5f)
    {
        float a = yaw * MathF.PI / 180; var x = new Vector3(MathF.Cos(a), 0, -MathF.Sin(a)) * h.X; var z = new Vector3(MathF.Sin(a), 0, MathF.Cos(a)) * h.Z; var y = new Vector3(0, h.Y, 0); Span<Vector3> p = [m - x - y - z, m + x - y - z, m + x - y + z, m - x - y + z, m - x + y - z, m + x + y - z, m + x + y + z, m - x + y + z];
        for (int i = 0; i < 4; i++) { Line(p[i], p[(i + 1) % 4], edge, w); Line(p[4 + i], p[4 + (i + 1) % 4], edge, w); Line(p[i], p[i + 4], edge, w); if ((fill >> 24) != 0) Quad(p[i], p[(i + 1) % 4], p[4 + (i + 1) % 4], p[4 + i], fill); } if ((fill >> 24) != 0) { Quad(p[0], p[1], p[2], p[3], fill); Quad(p[4], p[5], p[6], p[7], fill); }
    }
    public void Circle(Vector3 m, Vector3 u, Vector3 v, float r, uint c, float w = 1.5f, int n = 40) { var a = m + u * r; for (int i = 1; i <= n; i++) { float t = i * MathF.Tau / n; var b = m + (u * MathF.Cos(t) + v * MathF.Sin(t)) * r; Line(a, b, c, w); a = b; } }

    static Shader? _ls, _ts;
    public unsafe void Draw(Matrix4x4 vp, Vector2 screen, float alpha = 1, float bias = 0)
    {
        if (Empty) return; _ls ??= new Shader("layout(location=0) in vec3 a; layout(location=1) in vec3 b; layout(location=2) in vec3 q; layout(location=3) in vec4 c; uniform mat4 vp; uniform vec2 s; uniform float bias; out vec4 C; void main(){ vec4 A=vp*vec4(a,1), B=vp*vec4(b,1); float e=0.02*max(abs(A.w),abs(B.w))*0.0+1.0; if(A.w<e&&B.w>=e) A=mix(A,B,(e-A.w)/(B.w-A.w)); else if(B.w<e&&A.w>=e) B=mix(B,A,(e-B.w)/(A.w-B.w)); vec2 d=(B.xy/B.w-A.xy/A.w)*s; float l=length(d); d=l>1e-5?d/l:vec2(1,0); vec4 p=q.y<0.5?A:B; p.xy+=vec2(-d.y,d.x)*q.x*q.z/s*p.w; p.z-=bias*p.w; C=c; gl_Position=p; }", "in vec4 C; uniform float al; out vec4 o; void main(){ o=vec4(C.rgb,C.a*al); }");
        _ts ??= new Shader("layout(location=0) in vec3 p; layout(location=1) in vec4 c; uniform mat4 vp; uniform float bias; out vec4 C; void main(){ gl_Position=vp*vec4(p,1); gl_Position.z-=bias*gl_Position.w; C=c; }", "in vec4 C; uniform float al; out vec4 o; void main(){ o=vec4(C.rgb,C.a*al); }");
        if (_la == 0) { _la = GL.GenVertexArray(); _lb = GL.GenBuffer(); GL.BindVertexArray(_la); GL.BindBuffer(BufferTarget.ArrayBuffer, _lb); int st = sizeof(LV); for (int i = 0; i < 3; i++) { GL.EnableVertexAttribArray(i); GL.VertexAttribPointer(i, 3, VertexAttribPointerType.Float, false, st, 12 * i); } GL.EnableVertexAttribArray(3); GL.VertexAttribPointer(3, 4, VertexAttribPointerType.UnsignedByte, true, st, 36); _ta = GL.GenVertexArray(); _tb = GL.GenBuffer(); GL.BindVertexArray(_ta); GL.BindBuffer(BufferTarget.ArrayBuffer, _tb); GL.EnableVertexAttribArray(0); GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, 16, 0); GL.EnableVertexAttribArray(1); GL.VertexAttribPointer(1, 4, VertexAttribPointerType.UnsignedByte, true, 16, 12); }
        if (_dirty) { fixed (LV* p = CollectionsMarshal.AsSpan(_l)) { GL.BindBuffer(BufferTarget.ArrayBuffer, _lb); GL.BufferData(BufferTarget.ArrayBuffer, _l.Count * sizeof(LV), (nint)p, BufferUsageHint.DynamicDraw); } fixed (TV* p = CollectionsMarshal.AsSpan(_t)) { GL.BindBuffer(BufferTarget.ArrayBuffer, _tb); GL.BufferData(BufferTarget.ArrayBuffer, _t.Count * 16, (nint)p, BufferUsageHint.DynamicDraw); } _nl = _l.Count; _nt = _t.Count; _dirty = false; }
        if (_nt > 0) { _ts.Use(); _ts.Set("vp", vp); _ts.Set("al", alpha); _ts.Set("bias", bias); GL.BindVertexArray(_ta); GL.DrawArrays(PrimitiveType.Triangles, 0, _nt); } if (_nl > 0) { _ls.Use(); _ls.Set("vp", vp); _ls.Set("al", alpha); _ls.Set("bias", bias * 2); GL.Uniform2(_ls["s"], screen.X, screen.Y); GL.BindVertexArray(_la); GL.DrawArrays(PrimitiveType.Triangles, 0, _nl); }
    }
    public void Dispose() { if (_la == 0) return; GL.DeleteVertexArray(_la); GL.DeleteVertexArray(_ta); GL.DeleteBuffer(_lb); GL.DeleteBuffer(_tb); _la = 0; }
}
