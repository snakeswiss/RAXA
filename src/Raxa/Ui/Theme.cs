// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using System.Runtime.InteropServices;
using ImGuiNET;

namespace Raxa.Ui;

/// <summary>Colours and fonts.</summary>
static unsafe class Theme
{
    static Vector4 C(uint rgb, float a = 1) => new((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f, a);
    public static readonly Vector4 Bg = C(0x141316), Panel = C(0x1D1B20), Raised = C(0x2A272E), High = C(0x3A353F), Border = C(0x38333C), Text = C(0xECE6DC), Muted = C(0x9B948B), Accent = C(0xE4572E), Warm = C(0xF2A65A), Good = C(0x6CC17B), Info = C(0x6AA9E8), Bad = C(0xEF5350), View = C(0x232128);
    public static float S = 1; public static ImFontPtr Body, Bold, Title, Huge, Small, Mono; static readonly List<nint> _keep = []; static string _lang = ""; static float _scale;
    public static uint U(Vector4 c, float a = 1) => ImGui.ColorConvertFloat4ToU32(c with { W = c.W * a });

    public static void Style()
    {
        var s = ImGui.GetStyle(); ImGui.StyleColorsDark(); s.WindowRounding = 8; s.ChildRounding = 6; s.FrameRounding = 5; s.PopupRounding = 7; s.GrabRounding = 4; s.ScrollbarRounding = 6; s.TabRounding = 5; s.WindowBorderSize = 1; s.FrameBorderSize = 0; s.PopupBorderSize = 1; s.FramePadding = new(9, 6); s.ItemSpacing = new(8, 7); s.ItemInnerSpacing = new(7, 5); s.WindowPadding = new(12, 12); s.ScrollbarSize = 12; s.GrabMinSize = 12; s.IndentSpacing = 16; s.WindowTitleAlign = new(0, .5f); s.DisabledAlpha = .45f;
        var c = s.Colors; void P(ImGuiCol k, Vector4 v) => c[(int)k] = v; P(ImGuiCol.Text, Text); P(ImGuiCol.TextDisabled, Muted); P(ImGuiCol.WindowBg, Panel); P(ImGuiCol.ChildBg, default); P(ImGuiCol.PopupBg, C(0x232026)); P(ImGuiCol.Border, Border); P(ImGuiCol.FrameBg, Raised); P(ImGuiCol.FrameBgHovered, High); P(ImGuiCol.FrameBgActive, C(0x4A434F)); P(ImGuiCol.TitleBg, Panel); P(ImGuiCol.TitleBgActive, C(0x2B252B)); P(ImGuiCol.TitleBgCollapsed, Panel);
        P(ImGuiCol.ScrollbarBg, default); P(ImGuiCol.ScrollbarGrab, High); P(ImGuiCol.ScrollbarGrabHovered, C(0x554D5A)); P(ImGuiCol.ScrollbarGrabActive, C(0x6A6070)); P(ImGuiCol.CheckMark, Accent); P(ImGuiCol.SliderGrab, Accent); P(ImGuiCol.SliderGrabActive, Warm); P(ImGuiCol.Button, Raised); P(ImGuiCol.ButtonHovered, High); P(ImGuiCol.ButtonActive, C(0x4A434F)); P(ImGuiCol.Header, C(0xE4572E, .28f)); P(ImGuiCol.HeaderHovered, C(0xE4572E, .20f)); P(ImGuiCol.HeaderActive, C(0xE4572E, .40f)); P(ImGuiCol.Separator, Border); P(ImGuiCol.SeparatorHovered, Accent); P(ImGuiCol.SeparatorActive, Accent);
        P(ImGuiCol.ResizeGrip, default); P(ImGuiCol.ResizeGripHovered, Accent); P(ImGuiCol.Tab, Panel); P(ImGuiCol.TabHovered, High); P(ImGuiCol.TabSelected, Raised); P(ImGuiCol.TextSelectedBg, C(0xE4572E, .40f)); P(ImGuiCol.NavCursor, Warm); P(ImGuiCol.ModalWindowDimBg, new(0, 0, 0, .55f)); P(ImGuiCol.TableHeaderBg, Raised); P(ImGuiCol.TableBorderLight, Border); P(ImGuiCol.TableBorderStrong, Border); P(ImGuiCol.TableRowBgAlt, new(1, 1, 1, .025f)); P(ImGuiCol.DragDropTarget, Warm); P(ImGuiCol.PlotHistogram, Accent);
    }

    /// <summary>True when the fonts were made anew.</summary>
    public static bool Fonts(string lang, float scale)
    {
        if (lang == _lang && Math.Abs(scale - _scale) < .01f) return false; _lang = lang; _scale = scale; S = scale; var io = ImGui.GetIO(); io.Fonts.Clear(); foreach (var k in _keep) Marshal.FreeHGlobal(k); _keep.Clear();
        nint Data(string n, out int len) { var b = Loc.Asset(n); len = b.Length; var p = Marshal.AllocHGlobal(len); Marshal.Copy(b, 0, p, len); _keep.Add(p); return p; }
        nint Range(params ushort[] r) { var p = Marshal.AllocHGlobal(2 * r.Length); fixed (ushort* q = r) Buffer.MemoryCopy(q, (void*)p, 2 * r.Length, 2 * r.Length); _keep.Add(p); return p; }
        nint latin = Range(0x20, 0x24F, 0x400, 0x52F, 0x2010, 0x203F, 0x20AC, 0x20AC, 0x2190, 0x2193, 0x2260, 0x2265, 0xFFFD, 0xFFFD, 0), cjk = Range(0x2026, 0x2026, 0x3000, 0x30FF, 0x4E00, 0x9FFF, 0xAC00, 0xD7A3, 0xFF01, 0xFF60, 0), arab = Range(0x600, 0x6FF, 0xFD3E, 0xFD3F, 0xFE70, 0xFEFC, 0);
        // the names of the other languages in the list
        var names = string.Concat(Loc.All.Where(a => a.code is "ja" or "ko" or "zh").Select(a => a.name)); 
        ImFontPtr Font(string file, float px, bool all)
        {
            var cfg = ImGuiNative.ImFontConfig_ImFontConfig(); cfg->FontDataOwnedByAtlas = 0; cfg->OversampleH = 2; cfg->OversampleV = 1; cfg->PixelSnapH = 1; var d = Data(file, out int n); var f = io.Fonts.AddFontFromMemoryTTF(d, n, MathF.Round(px * scale), cfg, latin); if (all) { cfg->MergeMode = 1; cfg->OversampleH = 1;
                void Merge(string fn, nint r, float k) { var q = Data(fn, out int m); io.Fonts.AddFontFromMemoryTTF(q, m, MathF.Round(px * scale * k), cfg, r); } foreach (var (code, fn) in new[] { ("ja", "ja.otf"), ("ko", "ko.otf"), ("zh", "zh.otf") }) { if (code == lang) { Merge(fn, cjk, 1); continue; } var own = Loc.All.First(a => a.code == code).name.SelectMany(c => new ushort[] { c, c }).Append((ushort)0).ToArray(); if (lang is not ("ja" or "zh")) Merge(fn, Range(own), 1); } Merge("ar.ttf", arab, 1.3f); }
            ImGuiNative.ImFontConfig_destroy(cfg); return f;
        }
        Body = Font("ui.ttf", 16, true); Bold = Font("ui_bold.ttf", 16, true); Title = Font("title.ttf", 26, lang is "ru" or "ja" or "ko" or "zh" or "ar"); Small = Font("ui.ttf", 13.5f, true); Huge = Font("title.ttf", 50, false); Mono = Font("mono.ttf", 14.5f, false); io.Fonts.Flags |= ImFontAtlasFlags.NoPowerOfTwoHeight; io.Fonts.TexDesiredWidth = lang is "ja" or "ko" or "zh" ? 4096 : 2048; return true;
    }
}
