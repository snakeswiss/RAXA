// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using ImGuiNET;
using Raxa.Core;

namespace Raxa.Ui;

/// <summary>Controls. Texts come in the language of the program; Arabic is put into drawing order here.</summary>
static class W
{
    static float S => Theme.S; public static float Width => ImGui.GetContentRegionAvail().X;
    static string V(string s) => Loc.Show(s);
    /// <summary>Test runs find controls by their text.</summary>
    public static readonly Dictionary<string, (Vector2 a, Vector2 b)> Seen = [];
    static void Note(string t) { int i = t.IndexOf("##", StringComparison.Ordinal); if (i > 0) t = t[..i]; Seen[t] = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax()); }

    public static void Tip(string? t) { if (string.IsNullOrEmpty(t) || !ImGui.IsItemHovered(ImGuiHoveredFlags.DelayShort | ImGuiHoveredFlags.AllowWhenDisabled)) return; ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(10, 8) * S); if (ImGui.BeginTooltip()) { Para(t, 340 * S); ImGui.EndTooltip(); } ImGui.PopStyleVar(); }

    public static bool Btn(string t, Ico i = Ico.None, bool main = false, float w = 0, string? tip = null, bool on = true)
    {
        ImGui.BeginDisabled(!on); if (main) { ImGui.PushStyleColor(ImGuiCol.Button, Theme.Accent); ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Theme.Accent * 1.12f); ImGui.PushStyleColor(ImGuiCol.ButtonActive, Theme.Accent * .85f); ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1, .98f, .95f, 1)); ImGui.PushFont(Theme.Bold); }
        int h = t.IndexOf("##", StringComparison.Ordinal); var show = V(h >= 0 ? t[..h] : t); float ic = i == Ico.None ? 0 : 20 * S; var sz = ImGui.CalcTextSize(show); float ww = w < 0 ? Width : w > 0 ? w : sz.X + ic + 22 * S, hh = ImGui.GetFrameHeight(); var p = ImGui.GetCursorScreenPos(); bool r = ImGui.Button("##b" + t, new(ww, hh)); var dl = ImGui.GetWindowDrawList(); uint c = ImGui.GetColorU32(ImGuiCol.Text); float x = p.X + MathF.Max(8 * S, (ww - sz.X - ic) / 2); if (ic > 0) Icons.Draw(dl, i, new(x, p.Y + (hh - 15 * S) / 2), 15 * S, c); dl.PushClipRect(p, p + new Vector2(ww - 4 * S, hh), true); dl.AddText(new(x + ic, p.Y + (hh - sz.Y) / 2), c, show); dl.PopClipRect();
        if (main) { ImGui.PopFont(); ImGui.PopStyleColor(4); } ImGui.EndDisabled(); Note(t); Tip(tip); return r;
    }

    public static bool Icon(string id, Ico i, string tip, bool active = false, float size = 0, bool on = true)
    {
        float s = size > 0 ? size : 32 * S; ImGui.BeginDisabled(!on); if (active) { ImGui.PushStyleColor(ImGuiCol.Button, Theme.Accent); ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Theme.Accent * 1.1f); } else ImGui.PushStyleColor(ImGuiCol.Button, default(Vector4)); var p = ImGui.GetCursorScreenPos(); bool r = ImGui.Button("##i" + id, new(s, s)); float k = s * .56f; Icons.Draw(ImGui.GetWindowDrawList(), i, p + new Vector2((s - k) / 2), k, ImGui.GetColorU32(active ? new Vector4(1, 1, 1, 1) : Theme.Text)); ImGui.PopStyleColor(active ? 2 : 1); ImGui.EndDisabled(); Seen[id] = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax()); Tip(tip); return r;
    }

    public static void Label(string t, Vector4? c = null, ImFontPtr? f = null) { if (f is { } q) ImGui.PushFont(q); ImGui.PushStyleColor(ImGuiCol.Text, c ?? Theme.Text); ImGui.TextUnformatted(V(t)); ImGui.PopStyleColor(); if (f != null) ImGui.PopFont(); }
    /// <summary>Text over several lines.</summary>
    public static void Para(string t, float w = 0, Vector4? c = null, ImFontPtr? f = null)
    {
        if (f is { } q) ImGui.PushFont(q); if (w <= 0) w = Width; ImGui.PushStyleColor(ImGuiCol.Text, c ?? Theme.Text); if (!Loc.Rtl) { ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + w); ImGui.TextUnformatted(t); ImGui.PopTextWrapPos(); }
        else foreach (var l in t.Split('\n')) { var line = ""; void Put() { var s = V(line); float x = ImGui.GetCursorPosX(); ImGui.SetCursorPosX(x + MathF.Max(0, w - ImGui.CalcTextSize(s).X)); ImGui.TextUnformatted(s); } foreach (var word in l.Split(' ')) { var next = line.Length == 0 ? word : line + " " + word; if (line.Length > 0 && ImGui.CalcTextSize(V(next)).X > w) { Put(); line = word; } else line = next; } Put(); }
        ImGui.PopStyleColor(); if (f != null) ImGui.PopFont();
    }
    public static void Hint(string t) { Para(t, 0, Theme.Muted, Theme.Small); }

    public static void Head(string t, Ico i = Ico.None)
    {
        ImGui.Dummy(new(0, 3 * S)); var p = ImGui.GetCursorScreenPos(); var dl = ImGui.GetWindowDrawList(); float h = 22 * S; dl.AddRectFilled(p + new Vector2(0, 3 * S), p + new Vector2(3 * S, h - 3 * S), Theme.U(Theme.Accent)); float x = 11 * S; if (i != Ico.None) { Icons.Draw(dl, i, p + new Vector2(x, 3 * S), 16 * S, Theme.U(Theme.Warm)); x += 23 * S; } ImGui.PushFont(Theme.Bold); var s = V(t); dl.AddText(p + new Vector2(x, (h - ImGui.GetFontSize()) / 2), Theme.U(Theme.Text), s); ImGui.PopFont(); ImGui.Dummy(new(Width, h));
    }

    /// <summary>Label on the left, room for a control on the right.</summary>
    public static void Row(string t, float share = .42f) { float w = Width, x = ImGui.GetCursorPosX(); int cut = t.IndexOf("##", StringComparison.Ordinal); if (cut >= 0) t = t[..cut]; var s = V(t); float lw = w * share; bool small = ImGui.CalcTextSize(s).X > lw - 6 * S; if (small) ImGui.PushFont(Theme.Small); ImGui.AlignTextToFramePadding(); var p = ImGui.GetCursorScreenPos(); ImGui.PushClipRect(p, p + new Vector2(lw - 3 * S, ImGui.GetFrameHeight()), true); ImGui.PushStyleColor(ImGuiCol.Text, Theme.Muted); ImGui.TextUnformatted(s); ImGui.PopStyleColor(); ImGui.PopClipRect(); bool over = ImGui.CalcTextSize(s).X > lw - 4 * S; if (small) ImGui.PopFont(); if (over) Tip(t); ImGui.SameLine(); ImGui.SetCursorPosX(x + lw); ImGui.SetNextItemWidth(w - lw); }

    public static bool Check(string t, ref bool v, string? tip = null) 
    {
        int h = t.IndexOf("##", StringComparison.Ordinal); var s = V(h >= 0 ? t[..h] : t); float b = 18 * S, f = ImGui.GetFrameHeight(); var p = ImGui.GetCursorScreenPos(); float room = Width - b - 9 * S; var ts = ImGui.CalcTextSize(s); bool small = ts.X > room; if (small) { ImGui.PushFont(Theme.Small); ts = ImGui.CalcTextSize(s); } bool r = ImGui.InvisibleButton("##c" + t, new(MathF.Min(Width, b + 9 * S + ts.X), f)); bool hov = ImGui.IsItemHovered(); if (r) v = !v; var dl = ImGui.GetWindowDrawList(); float al = ImGui.GetStyle().Alpha; var q = p + new Vector2(0, (f - b) / 2); dl.AddRectFilled(q, q + new Vector2(b), Theme.U(v ? Theme.Accent : hov ? Theme.High : Theme.Raised, al), 5 * S); if (!v) dl.AddRect(q, q + new Vector2(b), Theme.U(hov ? Theme.Muted : Theme.Border, al), 5 * S); else Icons.Draw(dl, Ico.Check, q + new Vector2(2.5f * S), b - 5 * S, Theme.U(new(1, 1, 1, 1), al));
        dl.PushClipRect(p, p + new Vector2(Width, f), true); dl.AddText(p + new Vector2(b + 9 * S, (f - ts.Y) / 2), Theme.U(Theme.Text, al), s); dl.PopClipRect(); if (small) ImGui.PopFont(); Note(t); Tip(tip ?? (small && ts.X > room ? t : null)); return r;
    }
    public static bool Combo(string label, ref int v, IReadOnlyList<string> l, string? tip = null) { Row(label); bool r = false; if (ImGui.BeginCombo("##" + label, v >= 0 && v < l.Count ? V(l[v]) : "")) { for (int i = 0; i < l.Count; i++) { if (ImGui.Selectable(V(l[i]) + "##" + i, i == v)) { v = i; r = true; } Note(l[i]); } ImGui.EndCombo(); } Note(label); Tip(tip ?? (v >= 0 && v < l.Count && ImGui.CalcTextSize(V(l[v])).X > ImGui.GetItemRectSize().X - ImGui.GetFrameHeight() - 14 * S ? l[v] : null)); return r; }
    public static bool Text(string label, ref string v, int max = 200) { Row(label); bool r = ImGui.InputText("##" + label, ref v, (uint)max); Note(label); return r; }

    /// <summary>Metres for the user, world units inside.</summary>
    public static bool Metres(string label, ref double v, double lo = -1e6, double hi = 1e6, float speed = .02f) { Row(label); float f = (float)(v / 1000); bool r = ImGui.DragFloat("##" + label, ref f, speed, (float)(lo / 1000), (float)(hi / 1000), "%.2f m", ImGuiSliderFlags.AlwaysClamp); if (r) v = Math.Clamp(Math.Round(f * 1000), lo, hi); Note(label); return r; }
    public static bool Num(string label, ref double v, double lo, double hi, float speed = .1f, string fmt = "%.0f") { Row(label); float f = (float)v; bool r = ImGui.DragFloat("##" + label, ref f, speed, (float)lo, (float)hi, fmt, ImGuiSliderFlags.AlwaysClamp); if (r) v = Math.Clamp(f, lo, hi); Note(label); return r; }
    public static bool Slide(string label, ref double v, double lo, double hi, string fmt = "%.2f") { Row(label); float f = (float)v; bool r = ImGui.SliderFloat("##" + label, ref f, (float)lo, (float)hi, fmt, ImGuiSliderFlags.AlwaysClamp); if (r) v = f; Note(label); return r; }
    public static bool Int(string label, ref int v, int lo, int hi, float speed = .2f) { Row(label); bool r = ImGui.DragInt("##" + label, ref v, speed, lo, hi, "%d", ImGuiSliderFlags.AlwaysClamp); if (r) v = Math.Clamp(v, lo, hi); Note(label); return r; }
    static readonly Vector4[] Ax = [new(.93f, .36f, .28f, 1), new(.50f, .80f, .40f, 1), new(.38f, .62f, .95f, 1)];
    public static bool Vec(string label, ref V3 v, bool metres = true, float speed = .02f, string? fmt = null)
    {
        Label(label, Theme.Muted, Theme.Small); float w = (Width - 12 * S) / 3; bool r = false; ImGui.PushID(label); for (int i = 0; i < 3; i++) { if (i > 0) ImGui.SameLine(0, 6 * S); float f = (float)(metres ? v[i] / 1000 : v[i]); var p = ImGui.GetCursorScreenPos(); ImGui.SetNextItemWidth(w); if (ImGui.DragFloat("##" + i, ref f, speed, 0, 0, fmt ?? (metres ? "%.2f" : "%.0f"))) { v = v.With(i, metres ? Math.Round(f * 1000) : f); r = true; } ImGui.GetWindowDrawList().AddRectFilled(p, p + new Vector2(3 * S, ImGui.GetFrameHeight()), Theme.U(Ax[i]), 2 * S); } ImGui.PopID(); return r;
    }
    public static bool Color(string label, ref Vector3 c) { Row(label); var f = c / 255; bool r = ImGui.ColorEdit3("##" + label, ref f, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.PickerHueWheel); if (r) c = new(MathF.Round(f.X * 255), MathF.Round(f.Y * 255), MathF.Round(f.Z * 255)); ImGui.SameLine(); Label($"{c.X:0} {c.Y:0} {c.Z:0}", Theme.Muted, Theme.Small); return r; }
    public static bool Color(string label, byte[] c) { var v = new Vector3(c[0], c[1], c[2]); if (!Color(label, ref v)) return false; c[0] = (byte)v.X; c[1] = (byte)v.Y; c[2] = (byte)v.Z; return true; }
    public static void Same() => ImGui.SameLine(0, 6 * Theme.S);
    public static void Gap(float h = 4) => ImGui.Dummy(new(0, h * S));

    public static void Bar(string t, double share, string right)
    {
        var p = ImGui.GetCursorScreenPos(); float w = Width, h = 7 * S; var dl = ImGui.GetWindowDrawList(); Label(t, Theme.Muted, Theme.Small); ImGui.SameLine(); ImGui.PushFont(Theme.Small); float rw = ImGui.CalcTextSize(right).X; ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Width - rw); ImGui.TextUnformatted(right); ImGui.PopFont(); p = ImGui.GetCursorScreenPos(); var c = share > 1 ? Theme.Bad : share > .92 ? Theme.Warm : Theme.Good; dl.AddRectFilled(p, p + new Vector2(w, h), Theme.U(Theme.Raised), h / 2); dl.AddRectFilled(p, p + new Vector2(w * (float)Math.Clamp(share, .01, 1), h), Theme.U(c), h / 2); ImGui.Dummy(new(w, h + 3 * S));
    }
}
