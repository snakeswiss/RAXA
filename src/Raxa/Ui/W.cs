// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using ImGuiNET;
using Raxa.Core;

namespace Raxa.Ui;

/// <summary>Controls in the look of the games' online menus: rows with a label and a value, arrows, a red cursor, help at the foot.</summary>
static class W
{
    public static float S => Theme.S; public static float Width => ImGui.GetContentRegionAvail().X; public static string V(string s) => Loc.Show(s);
    /// <summary>Where each control was drawn, for the test runs.</summary>
    public static readonly Dictionary<string, (Vector2 a, Vector2 b)> Seen = [];
    static string Cut(string t) { int i = t.IndexOf("##", StringComparison.Ordinal); return i >= 0 ? t[..i] : t; }
    static void Note(string t, Vector2 a, Vector2 b) => Seen[Cut(t)] = (a, b);
    static ImDrawListPtr Dl => ImGui.GetWindowDrawList();
    static float Al => ImGui.GetStyle().Alpha;

    // ---------------------------------------------------------------- help line
    static string _ht = "", _hx = "", _nt = "", _nx = ""; public static bool InDialog;
    public static string HelpTitle => _ht; public static string HelpText => _hx;
    public static void Frame() { (_ht, _hx) = (_nt, _nx); _nt = _nx = ""; }
    public static void SetHelp(string title, string text) { _nt = Cut(title); _nx = text; }
    /// <summary>Help of the last control: in the help line, or beside the mouse in a window.</summary>
    public static void Tip(string? t, string title = "") { if (!string.IsNullOrEmpty(t) && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Hover(title, t); }
    static void Hover(string title, string? t)
    {
        if (string.IsNullOrEmpty(t)) return; if (!InDialog) { SetHelp(title, t); return; } ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(10, 8) * S); ImGui.PushStyleColor(ImGuiCol.PopupBg, Theme.Dark); if (ImGui.BeginTooltip()) { Para(t, 340 * S, Theme.White); ImGui.EndTooltip(); } ImGui.PopStyleColor(); ImGui.PopStyleVar();
    }

    // ---------------------------------------------------------------- text
    static readonly string[] _one = new string[0x500]; static string One(char c) => c < 0x500 ? _one[c] ??= c.ToString() : c.ToString();
    static float Gapx => Loc.Code is "ja" or "ko" or "zh" or "ar" ? 0 : .8f * S;
    public static string Up(string s) => Loc.Rtl ? s : s.ToUpperInvariant();
    public static float WidthOf(ImFontPtr f, string s, float gap = 0) { float w = 0; foreach (char c in s) w += f.GetCharAdvance(c) + gap; return w > 0 ? w - gap : 0; }
    static void Spaced(ImDrawListPtr dl, ImFontPtr f, Vector2 p, uint col, string s, float gap) { p = new(MathF.Floor(p.X), MathF.Floor(p.Y)); if (gap == 0) { dl.AddText(f, f.FontSize, p, col, s); return; } float x = p.X; foreach (char c in s) { if (c != ' ') dl.AddText(f, f.FontSize, new(MathF.Floor(x), p.Y), col, One(c)); x += f.GetCharAdvance(c) + gap; } }

    /// <summary>A text that always fits: without spacing, then in the small font, then cut. align: 0 left, .5 middle, 1 right. Returns whether it was cut.</summary>
    public static bool Fit(ImDrawListPtr dl, ImFontPtr f, Vector2 p, float room, float height, uint col, string s, float align = 0, bool spaced = true)
    {
        float g = spaced ? Gapx : 0, w = WidthOf(f, s, g); if (w > room && g > 0) { g = 0; w = WidthOf(f, s); } if (w > room && f.FontSize > Theme.Small.FontSize) { f = Theme.Small; w = WidthOf(f, s); } bool cut = false; if (w > room) { cut = true; float dots = WidthOf(f, ".."); int n = 0; w = 0; while (n < s.Length && w + f.GetCharAdvance(s[n]) + dots <= room) w += f.GetCharAdvance(s[n++]); s = Loc.Rtl ? ".." + s[^n..] : s[..n] + ".."; w += dots; } Spaced(dl, f, new(p.X + (room - w) * align, p.Y + (height - f.FontSize) / 2), col, s, g); return cut;
    }

    public static void Label(string t, Vector4? c = null, ImFontPtr? f = null) { if (f is { } q) ImGui.PushFont(q); ImGui.PushStyleColor(ImGuiCol.Text, c ?? Theme.Text); ImGui.TextUnformatted(V(t)); ImGui.PopStyleColor(); if (f != null) ImGui.PopFont(); }
    /// <summary>Small capitals over a group of controls.</summary>
    public static void Cap(string t, Vector4? c = null) { var p = ImGui.GetCursorScreenPos(); float h = Theme.Small.FontSize + 3 * S; Fit(Dl, Theme.Small, p, Width, h, Theme.U(c ?? Theme.Muted, Al), V(Up(t))); ImGui.Dummy(new(Width, h)); }
    /// <summary>Text over several lines.</summary>
    public static void Para(string t, float w = 0, Vector4? c = null, ImFontPtr? f = null)
    {
        if (f is { } q) ImGui.PushFont(q); if (w <= 0) w = Width; ImGui.PushStyleColor(ImGuiCol.Text, c ?? Theme.Text); if (!Loc.Rtl) { ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + w); ImGui.TextUnformatted(t); ImGui.PopTextWrapPos(); }
        else foreach (var l in t.Split('\n')) { var line = ""; void Put() { var s = V(line); float x = ImGui.GetCursorPosX(); ImGui.SetCursorPosX(x + MathF.Max(0, w - ImGui.CalcTextSize(s).X)); ImGui.TextUnformatted(s); } foreach (var word in l.Split(' ')) { var next = line.Length == 0 ? word : line + " " + word; if (line.Length > 0 && ImGui.CalcTextSize(V(next)).X > w) { Put(); line = word; } else line = next; } Put(); }
        ImGui.PopStyleColor(); if (f != null) ImGui.PopFont();
    }
    public static void Hint(string t) => Para(t, 0, Theme.Muted);
    public static void Same() => ImGui.SameLine(0, 6 * S);
    public static void Gap(float h = 4) => ImGui.Dummy(new(0, h * S));

    // ---------------------------------------------------------------- drawing
    public static void Hatch(ImDrawListPtr dl, Vector2 a, Vector2 b, uint col, float step = 6, float w = 2) { float h = b.Y - a.Y; dl.PushClipRect(a, b, true); for (float x = a.X - h; x < b.X; x += step * S) dl.AddLine(new(x, b.Y), new(x + h, a.Y), col, w * S); dl.PopClipRect(); }
    public static void Brackets(ImDrawListPtr dl, Vector2 a, Vector2 b, uint c, float l = 9, float t = 2)
    {
        l *= S; t = MathF.Max(1, MathF.Round(t * S)); void R(float x0, float y0, float x1, float y1) => dl.AddRectFilled(new(x0, y0), new(x1, y1), c); R(a.X, a.Y, a.X + l, a.Y + t); R(a.X, a.Y, a.X + t, a.Y + l); R(b.X - l, a.Y, b.X, a.Y + t); R(b.X - t, a.Y, b.X, a.Y + l); R(a.X, b.Y - t, a.X + l, b.Y); R(a.X, b.Y - l, a.X + t, b.Y); R(b.X - l, b.Y - t, b.X, b.Y); R(b.X - t, b.Y - l, b.X, b.Y);
    }
    public static void Arrow(ImDrawListPtr dl, Vector2 c, float s, int dir, uint col) { s *= S; dl.AddTriangleFilled(new(c.X + dir * s * .5f, c.Y), new(c.X - dir * s * .5f, c.Y - s * .6f), new(c.X - dir * s * .5f, c.Y + s * .6f), col); }
    public static void Cross(ImDrawListPtr dl, Vector2 c, float s, uint col, float w) { dl.AddLine(c - new Vector2(s), c + new Vector2(s), col, w); dl.AddLine(c + new Vector2(-s, s), c + new Vector2(s, -s), col, w); }

    // ---------------------------------------------------------------- rows
    const float H = 27;
    static void Up1() => ImGui.SetCursorPosY(ImGui.GetCursorPosY() - ImGui.GetStyle().ItemSpacing.Y);
    static uint RowColor(bool hot) => Theme.U(hot ? Theme.Accent : Theme.Row, Al);
    static bool LabelCell(string label, Vector2 a, float split, float h, bool hot) { Dl.AddRectFilled(a, new(split - S, a.Y + h - S), RowColor(hot)); return Fit(Dl, Theme.Bold, a + new Vector2(10 * S, 0), split - a.X - 16 * S, h - S, Theme.U(Theme.White, Al), V(Up(Cut(label)))); }

    /// <summary>A row with a value between two arrows. -1 and 1: an arrow, 2: the middle.</summary>
    static int Value(string label, string value, string? tip, float share, Vector4? col = null)
    {
        float h = H * S, w = Width; var a = ImGui.GetCursorScreenPos(); var b = a + new Vector2(w, h); float split = MathF.Floor(a.X + w * share); bool hit = ImGui.InvisibleButton("##v" + label, new(w, h)); bool hot = ImGui.IsItemHovered(); int r = 0; float mx = ImGui.GetIO().MousePos.X; if (hit) r = mx > split && mx < split + 26 * S ? -1 : mx > b.X - 26 * S ? 1 : 2; if (hot && ImGui.IsMouseClicked(ImGuiMouseButton.Right)) r = -1; bool cut = LabelCell(label, a, split, h, hot);
        Dl.AddRectFilled(new(split + S, a.Y), new(b.X, b.Y - S), RowColor(hot)); cut |= Fit(Dl, Theme.Bold, new(split + 22 * S, a.Y), b.X - split - 44 * S, h - S, Theme.U(hot ? Theme.White : col ?? Theme.White, Al), V(value), .5f); float y = (a.Y + b.Y - S) / 2; Arrow(Dl, new(split + 11 * S, y), 7, -1, Theme.U(Theme.White, Al)); Arrow(Dl, new(b.X - 11 * S, y), 7, 1, Theme.U(Theme.White, Al)); Note(label, a, b); if (hot) Hover(label, tip ?? (cut ? Cut(label) + ": " + value : null)); Up1(); return r;
    }
    /// <summary>Label on the left; the control that follows takes the light cell on the right.</summary>
    public static void Row(string t, float share = .46f)
    {
        float h = H * S, w = Width; var a = ImGui.GetCursorScreenPos(); float split = MathF.Floor(a.X + w * share); bool hot = ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(a, a + new Vector2(w, h)); if (LabelCell(t, a, split, h, hot) && hot) Hover(t, Cut(t)); Dl.AddRectFilled(new(split + S, a.Y), a + new Vector2(w, h - S), RowColor(false)); ImGui.SetCursorScreenPos(new(split + 3 * S, a.Y + 2 * S)); ImGui.SetNextItemWidth(a.X + w - split - 6 * S); ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(6 * S, (h - 5 * S - Theme.Body.FontSize) / 2)); _row = (a, h, w, t);
    }
    static (Vector2 a, float h, float w, string t) _row;
    public static void RowEnd(string? tip = null) { ImGui.PopStyleVar(); var (a, h, w, t) = _row; Note(t, a, a + new Vector2(w, h)); if (tip != null && ImGui.IsWindowHovered(ImGuiHoveredFlags.AllowWhenBlockedByActiveItem) && ImGui.IsMouseHoveringRect(a, a + new Vector2(w, h))) Hover(t, tip); ImGui.SetCursorScreenPos(a); ImGui.Dummy(new(w, h)); Up1(); }
    /// <summary>Something to read only.</summary>
    public static void Info(string t, string v, Vector4? c = null, float share = .46f)
    {
        float h = H * S, w = Width; var a = ImGui.GetCursorScreenPos(); float split = MathF.Floor(a.X + w * share); LabelCell(t, a, split, h, false); Dl.AddRectFilled(new(split + S, a.Y), a + new Vector2(w, h - S), Theme.U(Theme.Plain)); bool cut = Fit(Dl, Theme.Body, new(split + 10 * S, a.Y), a.X + w - split - 16 * S, h - S, Theme.U(c ?? Theme.Text, Al), V(v), 0, false); ImGui.Dummy(new(w, h)); if (cut && ImGui.IsItemHovered()) Hover(t, v); Up1();
    }

    public static bool Check(string t, ref bool v, string? tip = null) { bool wide = Width < 200 * S; if (Value(t, v ? App.L("ON") : App.L("OFF"), tip, wide ? .6f : .74f, v ? null : Theme.C(0xE0E0E0)) == 0) return false; v = !v; return true; }

    public static bool Combo(string label, ref int v, IReadOnlyList<string> l, string? tip = null)
    {
        int d = Value(label, v >= 0 && v < l.Count ? Up(l[v]) : "-", tip, .46f); var (a, b) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax()); bool r = false; if (l.Count == 0) return false; if (d == 2 && l.Count <= 2) d = 1; if (d is 1 or -1) { v = v < 0 ? 0 : (v + d + l.Count) % l.Count; return true; } ImGui.PushID(label); if (d == 2) ImGui.OpenPopup("##list");
        float x = MathF.Floor(a.X + (b.X - a.X) * .3f), line = 24 * S, hh = MathF.Min(l.Count * line + 8 * S, 380 * S); ImGui.SetNextWindowPos(new(x, a.Y + b.Y - a.Y + hh > ImGui.GetIO().DisplaySize.Y ? MathF.Max(0, a.Y - hh) : b.Y)); ImGui.SetNextWindowSize(new(b.X - x, hh)); ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(4, 4) * S); ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, default(Vector2)); if (ImGui.BeginPopup("##list")) { for (int i = 0; i < l.Count; i++) { if (Line(i + "", l[i], i == v)) { v = i; r = true; ImGui.CloseCurrentPopup(); } Note(l[i], ImGui.GetItemRectMin(), ImGui.GetItemRectMax()); } ImGui.EndPopup(); } ImGui.PopStyleVar(2); ImGui.PopID(); return r;
    }

    /// <summary>One line of a list. dark: on the frame instead of the panel.</summary>
    public static bool Line(string id, string t, bool on, string? right = null, bool dark = false, Vector4? col = null, float keep = 0, float height = 24, float indent = 0, Action<ImDrawListPtr, Vector2, uint>? mark = null, bool enabled = true, bool tree = false)
    {
        float h = height * S, w = Width; var a = ImGui.GetCursorScreenPos(); bool hit = ImGui.InvisibleButton("##l" + id, new(w, h)) && enabled; bool hot = ImGui.IsItemHovered() && enabled; var b = a + new Vector2(w, h); var bg = tree ? on ? Theme.Accent : hot ? Theme.Strip : Theme.Row : hot ? Theme.Accent : dark ? on ? Theme.F.Cursor : Theme.DarkRow : on ? Theme.Strip : Theme.Row; Dl.AddRectFilled(a, b - new Vector2(0, S), Theme.U(bg, Al * (hot && dark ? .75f : 1))); if (on && !tree) Dl.AddRectFilled(a, new(a.X + 4 * S, b.Y - S), Theme.U(Theme.White)); uint c = Theme.U(hot || on ? Theme.White : col ?? (dark ? Theme.C(0xD8DCCB) : Theme.White), Al * (enabled ? 1 : .5f)); float x = a.X + (9 + indent) * S; if (mark != null) { mark(Dl, new(x, a.Y + (h - S) / 2), c); x += 22 * S; } float rw = right == null ? 0 : MathF.Min(w * .5f, WidthOf(Theme.Small, right) + 12 * S); bool cut = Fit(Dl, Theme.Body, new(x, a.Y), b.X - x - 6 * S - rw - keep * S, h - S, c, V(t), 0, false); if (right != null) Fit(Dl, Theme.Small, new(b.X - rw - keep * S, a.Y), rw - 6 * S, h - S, c, right, 1, false); if (hot && cut) Hover("", t); return hit;
    }

    /// <summary>Heading that opens a list.</summary>
    static readonly HashSet<string> _open = [];
    public static bool Fold(string id, string t, Vector4 c) { bool on = _open.Contains(id); if (Line("f" + id, t, false, null, false, c, 0, 24, 0, (dl, p, col) => { float s = 4.5f * S; p.X += 4 * S; if (on) dl.AddTriangleFilled(p + new Vector2(-s, -s * .6f), p + new Vector2(s, -s * .6f), p + new Vector2(0, s * .8f), col); else dl.AddTriangleFilled(p + new Vector2(-s * .6f, -s), p + new Vector2(s * .8f, 0), p + new Vector2(-s * .6f, s), col); }, true, true)) { if (on) _open.Remove(id); else _open.Add(id); } return on; }

    // ---------------------------------------------------------------- buttons
    public static float BtnWidth(string t) => MathF.Max(WidthOf(Theme.Bold, V(Up(Cut(t))), Gapx) + 30 * S, 74 * S);
    public static bool Btn(string t, bool main = false, float w = 0, string? tip = null, bool on = true, bool chosen = false, float height = 29)
    {
        float ww = w < 0 ? Width : w > 0 ? w : BtnWidth(t), h = height * S; ImGui.BeginDisabled(!on); var a = ImGui.GetCursorScreenPos(); var b = a + new Vector2(ww, h); bool r = ImGui.InvisibleButton("##b" + t, new(ww, h)); bool hot = ImGui.IsItemHovered() && on, held = ImGui.IsItemActive(); Dl.AddRectFilled(a, b, Theme.U(held ? Theme.Down : hot || chosen ? Theme.Accent : main ? Theme.Main : Theme.Key, Al)); if (main) Dl.AddRectFilled(a, new(a.X + 4 * S, b.Y), Theme.U(hot ? Theme.White : Theme.Accent, Al)); bool cut = Fit(Dl, Theme.Bold, a + new Vector2(9 * S, 0), ww - 16 * S, h, Theme.U(Theme.White, Al), V(Up(Cut(t))), .5f); ImGui.EndDisabled(); Note(t, a, b); if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Hover(t, tip ?? (cut ? Cut(t) : null)); return r;
    }

    /// <summary>Square button with a sign, on the dark bars of the view.</summary>
    public static bool Icon(string id, Ico i, string tip, bool active = false, float size = 0, bool on = true, bool light = false)
    {
        float s = size > 0 ? size : 32 * S; ImGui.BeginDisabled(!on); var a = ImGui.GetCursorScreenPos(); var b = a + new Vector2(s); bool r = ImGui.InvisibleButton("##i" + id, new(s, s)); bool hot = ImGui.IsItemHovered(); if (active || hot || light) Dl.AddRectFilled(a, b, Theme.U(active || hot ? Theme.Accent : Theme.Key, Al * (hot && !active ? .8f : 1))); float k = s * .6f; Icons.Draw(Dl, i, a + new Vector2((s - k) / 2), k, Theme.U(Theme.White, Al), 1.8f); ImGui.EndDisabled(); Seen[id] = (a, b); if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) { int q = tip.IndexOf("  ", StringComparison.Ordinal); Hover(q > 0 ? tip[..q] : tip, q > 0 ? tip[(q + 2)..] : tip); } return r;
    }

    /// <summary>Dark band over a group.</summary>
    public static void Head(string t)
    {
        ImGui.Dummy(new(0, 3 * S)); float h = 24 * S, w = Width; var a = ImGui.GetCursorScreenPos(); var b = a + new Vector2(w, h); Dl.AddRectFilled(a, b, Theme.U(Theme.Strip)); Hatch(Dl, new(b.X - w * .35f, a.Y), b, Theme.X(0xFFFFFF, .08f)); Dl.AddRectFilled(a, new(a.X + 4 * S, b.Y), Theme.U(Theme.Accent)); Fit(Dl, Theme.Small, a + new Vector2(12 * S, 0), w - 20 * S, h, Theme.U(Theme.White), V(Up(t))); ImGui.Dummy(new(w, h));
    }
    /// <summary>Large dark title of a page.</summary>
    public static void Big(string t) { var a = ImGui.GetCursorScreenPos(); float h = Theme.Title.FontSize + 2 * S; Fit(Dl, Theme.Title, a, Width, h, Theme.U(Theme.Text), V(t), 0, false); ImGui.Dummy(new(Width, h)); }

    // ---------------------------------------------------------------- fields
    public static bool Text(string label, ref string v, int max = 200) { Row(label); ImGui.PushStyleColor(ImGuiCol.Text, Theme.FieldText); bool r = ImGui.InputText("##" + label, ref v, (uint)max); ImGui.PopStyleColor(); RowEnd(); return r; }
    static bool Drag(string label, ref float f, float speed, float lo, float hi, string fmt, string? tip = null)
    {
        float h = H * S, w = Width, share = .54f; var a = ImGui.GetCursorScreenPos(); float split = MathF.Floor(a.X + w * share), y = a.Y + (h - S) / 2; var b = a + new Vector2(w, h); bool hot = ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(a, b); bool cut = LabelCell(label, a, split, h, hot); Dl.AddRectFilled(new(split + S, a.Y), new(b.X, b.Y - S), RowColor(hot)); bool r = false; float was = f, step = speed * 10; ImGui.PushID(label);
        void End(float x, int dir) { ImGui.SetCursorScreenPos(new(x, a.Y)); ImGui.PushItemFlag(ImGuiItemFlags.ButtonRepeat, true); if (ImGui.InvisibleButton("##a" + dir, new(20 * S, h - S))) { was += dir * step; r = true; } ImGui.PopItemFlag(); Arrow(Dl, new(x + 10 * S, y), 7, dir, Theme.U(Theme.White, Al)); } End(split + S, -1); End(b.X - 20 * S, 1); if (r) f = lo < hi ? Math.Clamp(was, lo, hi) : was;
        ImGui.SetCursorScreenPos(new(split + 22 * S, a.Y + 2 * S)); ImGui.SetNextItemWidth(b.X - split - 43 * S); ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(4 * S, (h - 5 * S - Theme.Body.FontSize) / 2)); r |= ImGui.DragFloat("##f", ref f, speed, lo, hi, fmt, ImGuiSliderFlags.AlwaysClamp); ImGui.PopStyleVar(); ImGui.PopID(); ImGui.SetCursorScreenPos(a); ImGui.Dummy(new(w, h)); Note(label, a, b); if (hot) Hover(label, tip ?? (cut ? Cut(label) : null)); Up1(); return r;
    }
    /// <summary>Metres for the user, world units inside.</summary>
    public static bool Metres(string label, ref double v, double lo = -1e6, double hi = 1e6, float speed = .02f) { float f = (float)(v / 1000); bool r = Drag(label, ref f, speed, (float)(lo / 1000), (float)(hi / 1000), "%.2f m"); if (r) v = Math.Clamp(Math.Round(f * 1000), lo, hi); return r; }
    public static bool Num(string label, ref double v, double lo, double hi, float speed = .1f, string fmt = "%.0f") { float f = (float)v; bool r = Drag(label, ref f, speed, (float)lo, (float)hi, fmt); if (r) v = Math.Clamp(f, lo, hi); return r; }
    public static bool Slide(string label, ref double v, double lo, double hi, string fmt = "%.2f") { float f = (float)v; bool r = Drag(label, ref f, (float)(hi - lo) / 200, (float)lo, (float)hi, fmt); if (r) v = f; return r; }
    public static bool Int(string label, ref int v, int lo, int hi, float speed = .2f) { float f = v; bool r = Drag(label, ref f, MathF.Max(.1f, speed), lo, hi, "%.0f"); if (r) v = Math.Clamp((int)MathF.Round(f), lo, hi); return r; }
    static readonly Vector4[] Ax = [new(.86f, .20f, .14f, 1), new(.25f, .60f, .20f, 1), new(.16f, .38f, .80f, 1)];
    public static bool Vec(string label, ref V3 v, bool metres = true, float speed = .02f, string? fmt = null)
    {
        var a0 = ImGui.GetCursorScreenPos(); float full = Width, h = 21 * S; Dl.AddRectFilled(a0, a0 + new Vector2(full, h + 27 * S), RowColor(false)); Fit(Dl, Theme.Small, a0 + new Vector2(10 * S, 0), full - 16 * S, h, Theme.U(Theme.White), V(Up(label))); float w = (full - 16 * S) / 3; bool r = false; ImGui.PushID(label); ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(7 * S, (23 * S - Theme.Body.FontSize) / 2));
        for (int i = 0; i < 3; i++) { float f = (float)(metres ? v[i] / 1000 : v[i]); var p = a0 + new Vector2(4 * S + i * (w + 4 * S), h); ImGui.SetCursorScreenPos(p); ImGui.SetNextItemWidth(w); if (ImGui.DragFloat("##" + i, ref f, speed, 0, 0, fmt ?? (metres ? "%.2f" : "%.0f"))) { v = v.With(i, metres ? Math.Round(f * 1000) : f); r = true; } Dl.AddRectFilled(p, p + new Vector2(4 * S, 23 * S), Theme.U(Ax[i])); } ImGui.PopStyleVar(); ImGui.PopID(); ImGui.SetCursorScreenPos(a0); ImGui.Dummy(new(full, h + 28 * S)); Up1(); return r;
    }
    public static bool Color(string label, ref Vector3 c)
    {
        Row(label); ImGui.PopStyleVar(); var f = c / 255; var p = ImGui.GetCursorScreenPos(); float w = _row.a.X + _row.w - p.X - 3 * S, h = _row.h - 5 * S; bool r = false; ImGui.PushID(label); if (ImGui.InvisibleButton("##sw", new(w, h))) ImGui.OpenPopup("##pick"); Dl.AddRectFilled(p, p + new Vector2(w * .42f, h), Theme.U(new(f, 1))); Dl.AddRect(p, p + new Vector2(w * .42f, h), Theme.X(0xFFFFFF, .7f)); Fit(Dl, Theme.Small, new(p.X + w * .42f, p.Y), w * .58f, h, Theme.U(Theme.White), $"{c.X:0} {c.Y:0} {c.Z:0}", .5f, false); if (ImGui.BeginPopup("##pick")) { ImGui.SetNextItemWidth(230 * S); r = ImGui.ColorPicker3("##p", ref f, ImGuiColorEditFlags.PickerHueBar | ImGuiColorEditFlags.NoSidePreview); if (r) c = new(MathF.Round(f.X * 255), MathF.Round(f.Y * 255), MathF.Round(f.Z * 255)); ImGui.EndPopup(); } ImGui.PopID(); ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, default(Vector2)); RowEnd(); return r;
    }
    public static bool Color(string label, byte[] c) { var v = new Vector3(c[0], c[1], c[2]); if (!Color(label, ref v)) return false; c[0] = (byte)v.X; c[1] = (byte)v.Y; c[2] = (byte)v.Z; return true; }
    public static void Search(string id, ref string v, bool dark = false) { ImGui.SetNextItemWidth(-1); if (dark) { ImGui.PushStyleColor(ImGuiCol.FrameBg, Theme.C(0, .55f)); ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, Theme.C(0, .75f)); ImGui.PushStyleColor(ImGuiCol.FrameBgActive, Theme.C(0, .85f)); ImGui.PushStyleColor(ImGuiCol.Text, Theme.White); ImGui.PushStyleColor(ImGuiCol.TextDisabled, Theme.F.Dim with { W = .6f }); } ImGui.InputTextWithHint(id, V(App.L("Search")), ref v, 100); if (dark) ImGui.PopStyleColor(5); }

    /// <summary>How much of a limit is used.</summary>
    public static void Bar(string t, double share, string right)
    {
        float h = 24 * S, w = Width; var a = ImGui.GetCursorScreenPos(); var b = a + new Vector2(w, h - S); Dl.AddRectFilled(a, b, Theme.U(Theme.Strip)); var e = new Vector2(a.X + w * (float)Math.Clamp(share, .01, 1), b.Y); Dl.AddRectFilled(a, e, Theme.U(share > 1 ? Theme.Accent : share > .92 ? Theme.C(0xA87410) : Theme.C(0x4F7F2A))); Hatch(Dl, a, e, Theme.X(0, .16f), 8); float rw = WidthOf(Theme.Small, right); Fit(Dl, Theme.Small, a + new Vector2(8 * S, 0), w - rw - 26 * S, h - S, Theme.U(Theme.White), V(Up(t))); Fit(Dl, Theme.Small, new(b.X - rw - 8 * S, a.Y), rw + 2, h - S, Theme.U(Theme.White), right, 0, false); ImGui.Dummy(new(w, h)); Up1();
    }
}
