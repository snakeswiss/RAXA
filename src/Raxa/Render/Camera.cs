// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core;

namespace Raxa.Render;

sealed class Camera
{
    /// <summary>Point it turns round, and how far away it is.</summary>
    public Vector3 Focus; public float Dist = 20000, Yaw = 35, Pitch = 30, Fov = 55; public bool Flat;
    public int W = 1, H = 1; Vector3 _tf; float _td, _ty, _tp; float _go;

    /// <summary>The way it looks. Yaw 0 looks along -Z.</summary>
    public Vector3 Dir { get { float y = Yaw * MathF.PI / 180, p = Pitch * MathF.PI / 180; return new(-MathF.Sin(y) * MathF.Cos(p), -MathF.Sin(p), -MathF.Cos(y) * MathF.Cos(p)); } }
    public Vector3 Right { get { float y = Yaw * MathF.PI / 180; return new(MathF.Cos(y), 0, -MathF.Sin(y)); } }
    public Vector3 Up => Vector3.Cross(Right, Dir);
    public Vector3 Eye => Focus - Dir * Dist;
    public float Near => Flat ? -400000 : Math.Clamp(Dist * .01f, 20, 200);
    public float FarPlane = 900000;
    public Matrix4x4 View { get { var r = Right; var u = Up; var d = Dir; var e = Eye; return new(r.X, u.X, -d.X, 0, r.Y, u.Y, -d.Y, 0, r.Z, u.Z, -d.Z, 0, -Vector3.Dot(r, e), -Vector3.Dot(u, e), Vector3.Dot(d, e), 1); } }
    public Matrix4x4 Proj
    {
        get
        {
            float a = (float)W / Math.Max(1, H), n = Near, f = FarPlane; if (Flat) { float h = Dist * MathF.Tan(Fov * MathF.PI / 360), w = h * a; return new(1 / w, 0, 0, 0, 0, 1 / h, 0, 0, 0, 0, -2 / (f - n), 0, 0, 0, -(f + n) / (f - n), 1); }
            float t = 1 / MathF.Tan(Fov * MathF.PI / 360); return new(t / a, 0, 0, 0, 0, t, 0, 0, 0, 0, -(f + n) / (f - n), -1, 0, 0, -2 * f * n / (f - n), 0);
        }
    }
    public Matrix4x4 ViewProj => View * Proj;

    /// <summary>Place on the screen (pixels of the view), null behind the camera.</summary>
    public Vector2? Screen(Vector3 p) { var v = Vector4.Transform(new Vector4(p, 1), ViewProj); if (v.W < 1e-3f) return null; return new((v.X / v.W * .5f + .5f) * W, (.5f - v.Y / v.W * .5f) * H); }
    public (Vector3 o, Vector3 d) Ray(Vector2 s)
    {
        float x = 2 * s.X / W - 1, y = 1 - 2 * s.Y / H, t = MathF.Tan(Fov * MathF.PI / 360), a = (float)W / Math.Max(1, H); if (Flat) return (Focus - Dir * 300000 + Right * (x * t * a * Dist) + Up * (y * t * Dist), Dir); return (Eye, Vector3.Normalize(Dir + Right * (x * t * a) + Up * (y * t)));
    }
    /// <summary>World size of one pixel at a point.</summary>
    public float Pixel(Vector3 p) => 2 * MathF.Tan(Fov * MathF.PI / 360) * (Flat ? Dist : Math.Max(1, Vector3.Dot(p - Eye, Dir))) / Math.Max(1, H);

    public void Orbit(float dx, float dy) { _go = 0; Yaw -= dx * .3f; Pitch = Math.Clamp(Pitch + dy * .3f, -89.9f, 89.9f); }
    public void Look(float dx, float dy) { _go = 0; var e = Eye; Yaw -= dx * .2f; Pitch = Math.Clamp(Pitch + dy * .2f, -89.9f, 89.9f); Focus = e + Dir * Dist; }
    public void Pan(float dx, float dy) { _go = 0; float k = Pixel(Focus); Focus += (-Right * dx + Up * dy) * k; }
    public void Zoom(float n, Vector3? to = null) { _go = 0; float f = MathF.Pow(.85f, n), d = Math.Clamp(Dist * f, 150, 700000); if (to is { } p) Focus = Vector3.Lerp(p, Focus, d / Dist); Dist = d; }
    public void Walk(Vector3 v) { _go = 0; Focus += v; }

    public void Frame(Box b, float yaw = float.NaN, float pitch = float.NaN)
    {
        float r = MathF.Max(400, (float)b.Size.Length / 2); Go(b.Center.F, r / MathF.Sin(Fov * MathF.PI / 360) * (W < H ? (float)H / W : 1) * .95f, float.IsNaN(yaw) ? Yaw : yaw, float.IsNaN(pitch) ? Pitch : pitch);
    }
    public void Go(Vector3 f, float d, float yaw, float pitch) { _tf = f; _td = d; _ty = Yaw + MathF.IEEERemainder(yaw - Yaw, 360); _tp = pitch; _go = 1; }
    public void Jump() { if (_go > 0) { Focus = _tf; Dist = _td; Yaw = _ty; Pitch = _tp; _go = 0; } }
    public bool Tick(float dt) { if (_go <= 0) return false; float k = 1 - MathF.Exp(-dt * 12); Focus = Vector3.Lerp(Focus, _tf, k); Dist += (_td - Dist) * k; Yaw += (_ty - Yaw) * k; Pitch += (_tp - Pitch) * k; _go -= dt * 1.5f; if (_go <= 0) { _go = 1e-6f; Jump(); } return true; }
}
