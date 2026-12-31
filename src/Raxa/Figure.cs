// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Render;

namespace Raxa;

enum Pose { Stand, Crawl, Hang, Climb, Fall }

/// <summary>A plain soldier made of blocks, 1.75 m tall, for the walk over the map.</summary>
static class Figure
{
    static readonly Vector3 Cloth = new(.36f, .40f, .31f), Vest = new(.24f, .26f, .22f), Skin = new(.80f, .62f, .48f), Hair = new(.22f, .16f, .12f), Boot = new(.13f, .12f, .11f), Band = new(.89f, .34f, .18f);

    static void Part(Lines l, Matrix4x4 m, Vector3 lo, Vector3 hi, Vector3 c)
    {
        Span<Vector3> p = stackalloc Vector3[8]; for (int i = 0; i < 8; i++) p[i] = Vector3.Transform(new((i & 1) != 0 ? hi.X : lo.X, (i & 2) != 0 ? hi.Y : lo.Y, (i & 4) != 0 ? hi.Z : lo.Z), m);
        foreach (var (a, b, d, e) in Q) { var n = Vector3.Normalize(Vector3.Cross(p[b] - p[a], p[e] - p[a])); float s = .62f + .28f * n.Y + .14f * n.X - .08f * n.Z; l.Quad(p[a], p[b], p[d], p[e], Lines.Rgba(c.X * s * 1.25f, c.Y * s * 1.25f, c.Z * s * 1.25f)); }
    }
    static readonly (int, int, int, int)[] Q = [(2, 6, 7, 3), (0, 1, 5, 4), (4, 5, 7, 6), (1, 0, 2, 3), (5, 1, 3, 7), (0, 4, 6, 2)];

    /// <param name="step">Goes on with every metre walked.</param>
    public static void Draw(Lines l, Vector3 feet, float yaw, float step, float swing, Pose pose)
    {
        float a = yaw * MathF.PI / 180, s = MathF.Sin(step * 3.4f) * swing; var at = Matrix4x4.CreateRotationY(a) * Matrix4x4.CreateTranslation(feet); if (pose == Pose.Crawl) at = Matrix4x4.CreateRotationX(MathF.PI / 2 * .96f) * Matrix4x4.CreateTranslation(0, 190, -850) * at; float bob = pose == Pose.Stand ? MathF.Abs(MathF.Cos(step * 3.4f)) * swing * 35 : 0; var body = Matrix4x4.CreateRotationX(pose == Pose.Stand ? swing * .10f : 0) * Matrix4x4.CreateTranslation(0, 880 + bob, 0) * at;
        Matrix4x4 Joint(float x, float y, float rx, float rz, Matrix4x4 up) => Matrix4x4.CreateRotationX(rx) * Matrix4x4.CreateRotationZ(rz) * Matrix4x4.CreateTranslation(x, y, 0) * up; Part(l, body, new(-170, -40, -105), new(170, 160, 105), Cloth); Part(l, body, new(-205, 160, -125), new(205, 590, 130), Vest); Part(l, body, new(-60, 590, -55), new(60, 660, 55), Skin); Part(l, body, new(-95, 650, -110), new(95, 850, 100), Skin); Part(l, body, new(-105, 770, -125), new(105, 885, 60), Hair); Part(l, body, new(-108, 765, -128), new(108, 800, 108), Band); Part(l, body, new(-30, 700, -190), new(30, 790, -125), Band);
        for (int k = -1; k <= 1; k += 2)
        {
            float leg = pose switch { Pose.Hang => .05f * k + .15f * MathF.Sin(step * 2 + k), Pose.Climb => .5f * MathF.Sin(step * 5 + (k > 0 ? 0 : MathF.PI)) - .3f, Pose.Fall => .25f * k, Pose.Crawl => .25f * MathF.Sin(step * 4) * k, _ => -s * k * .75f }, knee = pose switch { Pose.Climb => .8f, Pose.Fall => .5f, Pose.Stand => MathF.Max(0, s * k) * .9f, _ => .05f };
            var hip = Joint(90 * k, 0, leg, 0, body); Part(l, hip, new(-75, -420, -80), new(75, 20, 85), Cloth); var kn = Joint(0, -420, knee, 0, hip); Part(l, kn, new(-62, -360, -65), new(62, 10, 65), Cloth); Part(l, kn, new(-68, -462, -75), new(68, -350, 165), Boot);
            float arm = pose switch { Pose.Hang => -3.05f, Pose.Climb => -2.5f + .45f * MathF.Sin(step * 5 + (k > 0 ? MathF.PI : 0)), Pose.Fall => -2.2f, Pose.Crawl => -2.7f + .3f * MathF.Sin(step * 4) * k, _ => s * k * .7f }, elbow = pose switch { Pose.Stand => -.25f - swing * .5f, Pose.Climb => -.6f, _ => -.12f };
            var sh = Joint(255 * k, 560, arm, pose == Pose.Stand ? .08f * k : 0, body); Part(l, sh, new(-52, -300, -58), new(52, 30, 58), Cloth); var el = Joint(0, -300, elbow, 0, sh); Part(l, el, new(-44, -240, -48), new(44, 10, 48), Cloth); Part(l, el, new(-40, -340, -45), new(40, -240, 45), Skin);
        }
    }
}
