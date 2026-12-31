// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using ImGuiNET;

namespace Raxa.Ui;

/// <summary>Backgrounds and frames in the style of the games' menus. Everything is drawn here, nothing comes from a disc.</summary>
static class Skin
{
    static float S => Theme.S;

    /// <summary>Dark, with the light of the game from the right and fine lines.</summary>
    public static void Backdrop(ImDrawListPtr dl, Vector2 a, Vector2 b)
    {
        var f = Theme.F; float w = b.X - a.X, h = b.Y - a.Y; dl.AddRectFilled(a, b, Theme.U(f.Base)); uint g0 = Theme.U(f.Glow, 0), g1 = Theme.U(f.Glow, .8f); dl.AddRectFilledMultiColor(a, b, g0, g1, g1, g0);
        uint d0 = Theme.X(0, 0), d1 = Theme.X(0, .78f); dl.AddRectFilledMultiColor(a, new(a.X + w * .62f, b.Y), d1, d0, d0, d1); dl.AddRectFilledMultiColor(new(a.X, b.Y - 150 * S), b, d0, d0, Theme.X(0, .7f), Theme.X(0, .7f)); Lines(dl, a, b, .19f);
    }
    public static void Lines(ImDrawListPtr dl, Vector2 a, Vector2 b, float strength) { float st = MathF.Max(2, MathF.Round(2 * S)); uint c = Theme.X(0, strength); for (float y = a.Y; y < b.Y; y += st) dl.AddRectFilled(new(a.X, y), new(b.X, y + 1), c); }

    public static void Panel(ImDrawListPtr dl, Vector2 a, Vector2 b) => dl.AddRectFilled(a, b, Theme.U(Theme.Panel));

    /// <summary>Dark strip with a caption.</summary>
    public static void Strip(ImDrawListPtr dl, Vector2 a, Vector2 b, string t, float keep = 0) { dl.AddRectFilled(a, b, Theme.U(Theme.Strip)); W.Hatch(dl, new(a.X + (b.X - a.X) * .6f, a.Y), b, Theme.X(0xFFFFFF, .06f)); dl.AddRectFilled(a, new(a.X + 4 * S, b.Y), Theme.U(Theme.Accent)); W.Fit(dl, Theme.Small, new(a.X + 12 * S, a.Y), b.X - a.X - 20 * S - keep, b.Y - a.Y, Theme.X(0xFFFFFF), W.V(W.Up(t))); }

    /// <summary>MPO in red or MPO+ in green.</summary>
    public static void Chip(ImDrawListPtr dl, Vector2 a, Vector2 b, int game) { dl.AddRectFilled(a, b, Theme.U(game == 2 ? Theme.C(0x84B539) : game == 1 ? Theme.C(0xDE1010) : Theme.C(0x5C5C5C))); W.Fit(dl, Theme.Small, a + new Vector2(4 * S, 0), b.X - a.X - 8 * S, b.Y - a.Y, game == 2 ? Theme.X(0x10180A) : 0xFFFFFFFF, game == 2 ? "MPO+" : game == 1 ? "MPO" : "-", .5f, false); }

    public static void Light(ImDrawListPtr dl, Vector2 c, float r, Vector4 col, bool pulse) { float g = pulse ? .35f + .25f * MathF.Sin((float)ImGui.GetTime() * 4) : .35f; dl.AddCircleFilled(c, r * 1.9f, Theme.U(col, g * .45f)); dl.AddCircleFilled(c, r, Theme.U(col)); dl.AddCircle(c, r, Theme.X(0x202020), 0, 1.5f * S); }
}
