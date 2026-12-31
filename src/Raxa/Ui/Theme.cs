// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;

namespace Raxa.Ui;

/// <summary>
/// Colours and fonts. The look follows the online menus of Portable Ops: a dark frame with the light of the game (red, or green
/// for Plus), a light grey panel with rows, a red cursor.
/// </summary>
static unsafe class Theme
{
    public static Vector4 C(uint rgb, float a = 1) => new((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);
    public static uint U(Vector4 c, float a = 1) => ImGui.ColorConvertFloat4ToU32(c with { W = c.W * a });
    public static uint X(uint rgb, float a = 1) => U(C(rgb, a));

    // the panel: light grey as in the online menus, or dark
    public static Vector4 Panel, Ink, Strip, Text, Muted, Row, Help, Good, Warm, Bad, Info, Field, FieldText, Key, Main, Plain;
    public static readonly Vector4 Accent = C(0xC80C0C), Down = C(0x9A0808), White = C(0xFFFFFF), Dark = C(0x10140C), DarkRow = C(0x161A12, .85f), Yellow = C(0xF0B83A), Green = C(0x2FD04A);
    public static bool Night;
    static void Colors()
    {
        if (!Night) { Panel = C(0xDEDEDE); Ink = C(0xCECECE); Strip = C(0x5C5C5C); Text = C(0x292929); Muted = C(0x4A4A4A); Row = C(0x8C8C8C); Help = C(0xADADAD); Good = C(0x2E8B2E); Warm = C(0x8A5A00); Bad = C(0xB01010); Info = C(0x1D3F8A); Field = C(0xF2F2F2); FieldText = C(0x1E1E1E); Key = C(0x707070); Main = C(0x3C3C3C); Plain = C(0xB5B5B5); }
        else { Panel = C(0x24281F); Ink = C(0x2B3025); Strip = C(0x434A38); Text = C(0xE8EADF); Muted = C(0xB4BAA4); Row = C(0x555C49); Help = C(0x343A2B); Good = C(0x9CD04A); Warm = C(0xF0B83A); Bad = C(0xFF6A5A); Info = C(0x9DBCF0); Field = C(0x14170F); FieldText = C(0xF0F0E8); Key = C(0x4C5341); Main = C(0x15180F); Plain = C(0x393F2F); }
    }
    public static readonly Vector4 View = C(0x1B1F18);

    /// <summary>The dark frame round it.</summary>
    public sealed record Frame(Vector4 Base, Vector4 Glow, Vector4 Cursor, Vector4 Bracket, Vector4 Hover, Vector4 Line, Vector4 Text, Vector4 Dim);
    static readonly Frame[] Frames =
    [
        new(C(0x060606), C(0x2A2622), C(0xA50808), C(0xD4CDB9), C(0x3A3836, .7f), C(0x5E5A55), C(0xFFFFFF), C(0xB5B0A6)),
        new(C(0x000000), C(0x701000), C(0xDE1010), C(0xDE1010), C(0x3A3A3A, .7f), C(0x8C8C8C), C(0xFFFFFF), C(0xB5B0A6)),
        new(C(0x0C1008), C(0x3E5A1C), C(0xA50808), C(0x84B539), C(0x4A5A30, .6f), C(0x6E7D4E), C(0xFFFFFF), C(0xC6CFB4)),
    ];
    /// <summary>0 no game, 1 Portable Ops, 2 Portable Ops Plus.</summary>
    public static int Game; public static Frame F => Frames[Math.Clamp(Game, 0, 2)];

    public static float S = 1;
    /// <summary>Text 17, bold 18, small capitals 14, headings 22, title 32, name 50.</summary>
    public static ImFontPtr Body, Bold, Small, Page, Title, Huge, Mono;
    static readonly List<nint> _keep = []; static string _lang = ""; static float _scale;

    public static void Style()
    {
        Colors(); var s = ImGui.GetStyle(); ImGui.StyleColorsLight(); s.WindowRounding = s.ChildRounding = s.FrameRounding = s.PopupRounding = s.GrabRounding = s.ScrollbarRounding = s.TabRounding = 0; s.WindowBorderSize = s.FrameBorderSize = s.ChildBorderSize = 0; s.PopupBorderSize = 1; s.FramePadding = new(7, 4); s.ItemSpacing = new(6, 4); s.ItemInnerSpacing = new(6, 4); s.WindowPadding = new(10, 10); s.ScrollbarSize = 10; s.GrabMinSize = 10; s.IndentSpacing = 12; s.DisabledAlpha = .5f;
        var c = s.Colors; void P(ImGuiCol k, Vector4 v) => c[(int)k] = v; P(ImGuiCol.Text, Text); P(ImGuiCol.TextDisabled, C(0x7A7A7A)); P(ImGuiCol.WindowBg, Panel); P(ImGuiCol.ChildBg, default); P(ImGuiCol.PopupBg, Panel); P(ImGuiCol.Border, Strip); P(ImGuiCol.FrameBg, Field); P(ImGuiCol.FrameBgHovered, Field); P(ImGuiCol.FrameBgActive, Field); P(ImGuiCol.ScrollbarBg, C(0, .12f)); P(ImGuiCol.ScrollbarGrab, C(0x7A7A7A)); P(ImGuiCol.ScrollbarGrabHovered, Accent); P(ImGuiCol.ScrollbarGrabActive, Accent);
        P(ImGuiCol.CheckMark, Accent); P(ImGuiCol.SliderGrab, Accent); P(ImGuiCol.SliderGrabActive, Down); P(ImGuiCol.Button, Key); P(ImGuiCol.ButtonHovered, Accent); P(ImGuiCol.ButtonActive, Down); P(ImGuiCol.Header, Accent); P(ImGuiCol.HeaderHovered, Accent); P(ImGuiCol.HeaderActive, Accent); P(ImGuiCol.Separator, Row); P(ImGuiCol.TextSelectedBg, C(0xE8A0A0)); P(ImGuiCol.NavCursor, Accent); P(ImGuiCol.ModalWindowDimBg, C(0, .62f)); P(ImGuiCol.TitleBg, Strip); P(ImGuiCol.TitleBgActive, Strip);
    }

    /// <summary>True when the fonts were made anew.</summary>
    public static bool Fonts(string lang, float scale)
    {
        if (lang == _lang && Math.Abs(scale - _scale) < .01f) return false; _lang = lang; _scale = scale; S = scale; var io = ImGui.GetIO(); io.Fonts.Clear(); foreach (var k in _keep) Marshal.FreeHGlobal(k); _keep.Clear(); var files = new Dictionary<string, (nint, int)>();
        (nint p, int n) Data(string n) { if (files.TryGetValue(n, out var f)) return f; var b = Loc.Asset(n); var p = Marshal.AllocHGlobal(b.Length); Marshal.Copy(b, 0, p, b.Length); _keep.Add(p); return files[n] = (p, b.Length); }
        nint Range(params ushort[] r) { var p = Marshal.AllocHGlobal(2 * r.Length); fixed (ushort* q = r) Buffer.MemoryCopy(q, (void*)p, 2 * r.Length, 2 * r.Length); _keep.Add(p); return p; }
        nint Of(IEnumerable<char> t) => Range([.. t.Where(c => c > 0x24F).Distinct().Order().SelectMany(c => new ushort[] { c, c }), 0]);
        nint latin = Range(0x20, 0x24F, 0x2010, 0x203F, 0x20AC, 0x20AC, 0x2190, 0x2193, 0x2260, 0x2265, 0xFFFD, 0xFFFD, 0), russian = Range(0x400, 0x52F, 0x2116, 0x2116, 0), wide = Range(0x3000, 0x30FF, 0x4E00, 0x9FFF, 0xAC00, 0xD7A3, 0xFF01, 0xFF60, 0), arab = Range(0x600, 0x6FF, 0xFD3E, 0xFD3F, 0xFE70, 0xFEFC, 0); var words = Of(Loc.Letters());
        ImFontPtr Font(string file, float px, bool bold, bool all, bool every = false)
        {
            var cfg = ImGuiNative.ImFontConfig_ImFontConfig(); cfg->FontDataOwnedByAtlas = 0; cfg->OversampleH = 2; cfg->OversampleV = 1; cfg->PixelSnapH = 1; var (d, n) = Data(file); var f = io.Fonts.AddFontFromMemoryTTF(d, n, MathF.Round(px * scale), cfg, latin); if (!all) { ImGuiNative.ImFontConfig_destroy(cfg); return f; } cfg->MergeMode = 1; cfg->OversampleH = 1;
            void Merge(string fn, nint r, float k, float up = 0) { var (q, m) = Data(fn); cfg->GlyphOffset = new(0, -MathF.Round(px * scale * up)); io.Fonts.AddFontFromMemoryTTF(q, m, MathF.Round(px * scale * k), cfg, r); }
            Merge(bold ? "ui_bold_ru.ttf" : "ui_ru.ttf", russian, .98f); foreach (var code in new[] { lang, "ja", "ko", "zh" }.Distinct()) if (code is "ja" or "ko" or "zh") { if (code == lang) { if (bold) Merge(code + "_bold.otf", words, .92f, .05f); if (every || !bold) Merge(code + ".otf", wide, .92f, .05f); } else Merge(code + (bold ? "_bold.otf" : ".otf"), Of(Loc.Every.First(a => a.code == code).name), .92f, .05f); } Merge(bold ? "ar_bold.ttf" : "ar.ttf", arab, 1.08f, .04f); ImGuiNative.ImFontConfig_destroy(cfg); return f;
        }
        Body = Font("ui.ttf", 17.5f, false, true); Bold = Font("ui_bold.ttf", 18, true, true); Small = Font("ui_bold.ttf", 14.5f, true, true); Page = Font("ui_bold.ttf", 21, true, true); Title = Font("ui_bold.ttf", 31, true, true); Huge = Font("ui_bold.ttf", 62, true, false); Mono = Font("mono.ttf", 14.5f, false, false); io.Fonts.Flags |= ImFontAtlasFlags.NoPowerOfTwoHeight; io.Fonts.TexDesiredWidth = lang is "ja" or "ko" or "zh" ? 4096 : 2048; return true;
    }
}
