// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Render;

namespace Raxa;

enum Pose { Stand, Crawl, Hang, Climb, Fall }

/// <summary>A plain soldier made of rounded pieces, 1.75 m tall, for the walk over the map.</summary>
static class Figure
{
    static readonly Vector3 Cloth = new(.36f, .40f, .31f), Vest = new(.24f, .26f, .22f), Skin = new(.80f, .62f, .48f), Hair = new(.22f, .16f, .12f), Boot = new(.13f, .12f, .11f), Band = new(.89f, .34f, .18f), Pack = new(.30f, .31f, .24f), Roll = new(.42f, .36f, .26f);

    /// <summary>Light on a point with this direction, 0..1.</summary>
    static Func<Vector3, Vector3, Vector3> _light = (_, _) => Vector3.One; static Vector3 _eye;

    /// <summary>A rounded piece between two heights: like a sausage, thick at both ends as given.</summary>
    static void Part(Lines l, Matrix4x4 m, Vector3 lo, Vector3 hi, Vector3 c, float round = 1, float top = 1, float low = 1)
    {
        const int N = 12, R = 7; var mid = (lo + hi) / 2; var h = (hi - lo) / 2; Span<Vector3> p = stackalloc Vector3[N * (R + 1)]; Span<uint> q = stackalloc uint[N * (R + 1)]; float cap = MathF.Min(h.Y, MathF.Min(h.X, h.Z) * round);
        for (int j = 0; j <= R; j++)
        {
            float y, r, ny; if (j <= 3) { float a = MathF.PI / 2 * (1 - j / 3f); y = -h.Y + cap * (1 - MathF.Sin(a)); r = MathF.Cos(a); ny = -MathF.Sin(a); } else { float a = MathF.PI / 2 * ((j - 4) / 3f); y = h.Y - cap * (1 - MathF.Sin(a)); r = MathF.Cos(a); ny = MathF.Sin(a); } float f = (y / h.Y + 1) / 2, w = low + (top - low) * f; r = MathF.Max(.05f, r); float edge = 1 - round + round * r;
            for (int i = 0; i < N; i++) { float a = (i + .5f) * MathF.Tau / N, sx = MathF.Sin(a), cz = MathF.Cos(a); float sq = 1 / MathF.Pow(MathF.Pow(MathF.Abs(sx), 3) + MathF.Pow(MathF.Abs(cz), 3), 1 / 3f); var v = Vector3.Transform(mid + new Vector3(sx * sq * h.X * w * edge, y, cz * sq * h.Z * w * edge), m); var n = Vector3.Normalize(Vector3.TransformNormal(new Vector3(sx / h.X * (1 - MathF.Abs(ny)), ny / MathF.Max(cap, 1), cz / h.Z * (1 - MathF.Abs(ny))), m)); float rim = MathF.Pow(1 - MathF.Abs(Vector3.Dot(n, Vector3.Normalize(_eye - v))), 3) * .16f; var k = c * (_light(v, n) + new Vector3(rim)); p[j * N + i] = v; q[j * N + i] = Lines.Rgba(k.X, k.Y, k.Z); }
        }
        for (int j = 0; j < R; j++) for (int i = 0; i < N; i++) { int a = j * N + i, b = j * N + (i + 1) % N; l.Tri(p[a], p[b], p[b + N], q[a], q[b], q[b + N]); l.Tri(p[a], p[b + N], p[a + N], q[a], q[b + N], q[a + N]); }
        for (int i = 1; i < N - 1; i++) { l.Tri(p[0], p[i + 1], p[i], q[0], q[i + 1], q[i]); int a = R * N; l.Tri(p[a], p[a + i], p[a + i + 1], q[a], q[a + i], q[a + i + 1]); }
    }

    /// <param name="step">Goes on with every metre walked.</param>
    public static void Draw(Lines l, Vector3 feet, float yaw, float step, float swing, Pose pose, Vector3 eye, Func<Vector3, Vector3, Vector3> light)
    {
        _light = light; _eye = eye;
        float a = yaw * MathF.PI / 180, s = MathF.Sin(step * 3.4f) * swing; var at = Matrix4x4.CreateRotationY(a) * Matrix4x4.CreateTranslation(feet); if (pose == Pose.Crawl) at = Matrix4x4.CreateRotationX(MathF.PI / 2 * .96f) * Matrix4x4.CreateTranslation(0, 190, -850) * at; float bob = pose == Pose.Stand ? MathF.Abs(MathF.Cos(step * 3.4f)) * swing * 35 : 0; var body = Matrix4x4.CreateRotationX(pose == Pose.Stand ? swing * .10f : 0) * Matrix4x4.CreateTranslation(0, 880 + bob, 0) * at;
        Matrix4x4 Joint(float x, float y, float rx, float rz, Matrix4x4 up) => Matrix4x4.CreateRotationX(rx) * Matrix4x4.CreateRotationZ(rz) * Matrix4x4.CreateTranslation(x, y, 0) * up; Part(l, body, new(-165, -70, -110), new(165, 170, 112), Cloth); Part(l, body, new(-190, 120, -118), new(190, 580, 122), Vest, .8f, 1.02f, .86f); Part(l, body, new(-172, 95, -120), new(172, 150, 122), Boot, .5f); Part(l, body, new(-135, 210, -225), new(135, 520, -90), Pack, .7f); Part(l, body, new(-115, 520, -190), new(115, 610, -90), Roll);
        foreach (int k in new[] { -110, 0, 110 }) Part(l, body, new(k - 48, 180, 95), new(k + 48, 310, 165), Pack, .5f); Part(l, body, new(-58, 540, -55), new(58, 690, 55), Skin); Part(l, body, new(-88, 655, -100), new(88, 880, 105), Skin, 1, 1.05f, .82f); Part(l, body, new(-98, 755, -118), new(98, 900, 88), Hair, 1); Part(l, body, new(-99, 772, -119), new(99, 812, 112), Band, .3f); Part(l, body, new(-16, 700, 95), new(16, 760, 122), Skin);
        var tail = Matrix4x4.CreateRotationX(.35f + swing * .7f + .06f * MathF.Sin(step * 5)) * Matrix4x4.CreateTranslation(0, 785, -118) * body; Part(l, tail, new(-26, -190, -8), new(-4, 0, 6), Band, .4f); Part(l, tail, new(2, -160, -8), new(24, 0, 6), Band, .4f);
        for (int k = -1; k <= 1; k += 2)
        {
            float leg = pose switch { Pose.Hang => .05f * k + .15f * MathF.Sin(step * 2 + k), Pose.Climb => .5f * MathF.Sin(step * 5 + (k > 0 ? 0 : MathF.PI)) - .3f, Pose.Fall => .25f * k, Pose.Crawl => .25f * MathF.Sin(step * 4) * k, _ => -s * k * .75f }, knee = pose switch { Pose.Climb => .8f, Pose.Fall => .5f, Pose.Stand => MathF.Max(0, s * k) * .9f, _ => .05f };
            var hip = Joint(90 * k, 0, leg, 0, body); Part(l, hip, new(-82, -450, -88), new(82, 60, 92), Cloth, 1, 1.05f, .82f); var kn = Joint(0, -420, knee, 0, hip); Part(l, kn, new(-66, -390, -72), new(66, 60, 70), Cloth, 1, 1.02f, .86f); Part(l, kn, new(-60, -462, -78), new(60, -270, 70), Boot, .8f); Part(l, kn, new(-58, -462, -40), new(58, -375, 175), Boot, .9f); Part(l, kn, new(-60, -45, 40), new(60, 65, 92), Boot, .8f);
            float arm = pose switch { Pose.Hang => -3.05f, Pose.Climb => -2.5f + .45f * MathF.Sin(step * 5 + (k > 0 ? MathF.PI : 0)), Pose.Fall => -2.2f, Pose.Crawl => -2.7f + .3f * MathF.Sin(step * 4) * k, _ => s * k * .7f }, elbow = pose switch { Pose.Stand => -.25f - swing * .5f, Pose.Climb => -.6f, _ => -.12f };
            var sh = Joint(212 * k, 528, arm, pose == Pose.Stand ? .08f * k : 0, body); Part(l, sh, new(-60, -325, -66), new(60, 55, 66), Cloth, 1, 1.08f, .82f); var el = Joint(0, -300, elbow, 0, sh); Part(l, el, new(-49, -260, -52), new(49, 45, 52), Cloth, 1, 1, .78f); Part(l, el, new(-36, -350, -46), new(36, -225, 46), Boot, 1);
        }
    }
}
