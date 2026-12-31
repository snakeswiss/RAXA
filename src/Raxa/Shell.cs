// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using ImGuiNET;
using Raxa.Core;
using Raxa.Core.Exchange;
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using Raxa.Render;
using Raxa.Ui;

namespace Raxa;

/// <summary>Frame of the window: menus, steps, list on the left, view, properties on the right, files below, help line.</summary>
sealed partial class App
{
    float _leftW = 250, _rightW = 348, _lowH = 150; bool _low3 = true; int _lowTab; const ImGuiWindowFlags Still = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoBackground;
    public bool BlenderKeys => Set.Keys == "blender";
    static int GameOf(Stage? s) => Memory.GameOf(s);

    void Whole(string id, Vector2 size) { ImGui.SetNextWindowPos(default); ImGui.SetNextWindowSize(size); ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, default(Vector2)); ImGui.Begin(id, Still); ImGui.PopStyleVar(); }

    void Work(Vector2 size, float dt)
    {
        if (Walking) { Whole("##walk", size); Viewport(default, size, dt); if (Walking) WalkHud(default, size); ImGui.Dummy(default); ImGui.End(); return; }
        Theme.Game = Doc!.Base == null ? 2 : GameOf(Doc.Base); Whole("##main", size); var dl = ImGui.GetWindowDrawList(); Skin.Backdrop(dl, default, size); float k = Theme.S, g = 6 * k, top = MenuBar(size.X), tabs = 31 * k, foot = 46 * k; StepTabs(new(0, top), new(size.X, tabs)); float y = top + tabs + g, h = size.Y - y - foot - g, lw = _leftW * k, rw = _rightW * k, low = _low3 ? _lowH * k : 24 * k, x1 = g + lw + g, x2 = size.X - g - rw;
        Panel("##left", new(g, y), new(lw, h), Step == Step.Finish ? L("Check") : L("On the map"), Outliner); Panel("##right", new(x2, y), new(rw, h), StepTitle(Step), RightPanel); Split("##sl", new(x1 - g, y), new(g, h), ref _leftW, 1, 190, 460, true); Split("##sr", new(x2 - g, y), new(g, h), ref _rightW, -1, 300, 560, true); float vw = x2 - g - x1, vh = h - low - g; if (_low3) Split("##sb", new(x1, y + vh), new(vw, g), ref _lowH, -1, 90, 420, false);
        ImGui.SetCursorPos(new(x1, y)); ImGui.BeginChild("##vpwin", new(vw, vh), ImGuiChildFlags.None, ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoNav); Viewport(ImGui.GetCursorScreenPos(), new(vw, vh), dt); if (!Walking) { var p = new Vector2(x1, y); ToolStrip(p); ViewStrip(p, new(vw, vh)); Compass(p, new(vw, vh)); Prompt(p, new(vw, vh)); ContextMenu(); } ImGui.Dummy(default); ImGui.EndChild(); W.Brackets(dl, new(x1 - 2 * k, y - 2 * k), new(x1 + vw + 2 * k, y + vh + 2 * k), Theme.U(Theme.F.Bracket), 14, 2);
        Browser(new(x1, y + vh + g), new(vw, low)); HelpLine(new(0, size.Y - foot), new(size.X, foot)); ImGui.SetCursorPos(size); ImGui.Dummy(default); ImGui.End(); if (_scriptOpen) ScriptWindow(size); Dragging();
    }

    /// <summary>Panel with a strip on top.</summary>
    static void Panel(string id, Vector2 p, Vector2 s, string title, Action body)
    {
        float k = Theme.S, st = 23 * k; var dl = ImGui.GetWindowDrawList(); Skin.Panel(dl, p, p + s); Skin.Strip(dl, p, new(p.X + s.X, p.Y + st), title); ImGui.SetCursorPos(p + new Vector2(8 * k, st + 6 * k)); ImGui.BeginChild(id, new(s.X - 14 * k, s.Y - st - 10 * k), ImGuiChildFlags.None, ImGuiWindowFlags.NoNav); body(); ImGui.EndChild();
    }
    static void Split(string id, Vector2 p, Vector2 s, ref float w, int sign, float lo, float hi, bool side) { ImGui.SetCursorPos(p); ImGui.InvisibleButton(id, s); if (ImGui.IsItemHovered() || ImGui.IsItemActive()) { ImGui.SetMouseCursor(side ? ImGuiMouseCursor.ResizeEW : ImGuiMouseCursor.ResizeNS); ImGui.GetWindowDrawList().AddRectFilled(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(), Theme.U(Theme.Accent, .7f)); } var d = ImGui.GetIO().MouseDelta; if (ImGui.IsItemActive()) w = Math.Clamp(w + sign * (side ? d.X : d.Y) / Theme.S, lo, hi); }

    // ---------------------------------------------------------------- menus
    static void DarkMenus() { ImGui.PushStyleColor(ImGuiCol.PopupBg, Theme.C(0x1A1E15)); ImGui.PushStyleColor(ImGuiCol.Text, Theme.White); ImGui.PushStyleColor(ImGuiCol.TextDisabled, Theme.C(0x9AA08C)); ImGui.PushStyleColor(ImGuiCol.Border, Theme.F.Bracket); ImGui.PushStyleColor(ImGuiCol.Separator, Theme.C(0x4A5340)); ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(6, 6) * Theme.S); ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(10, 6) * Theme.S); }
    static void DarkMenusEnd() { ImGui.PopStyleVar(2); ImGui.PopStyleColor(5); }
    static bool M(string t, string keys = "", bool on = true, bool ticked = false) { bool r = ImGui.MenuItem(Loc.Show(t), keys, ticked, on); W.Seen["menu:" + t] = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax()); return r; }
    static bool Sub(string t, bool on = true) => ImGui.BeginMenu(Loc.Show(t), on);

    float MenuBar(float w)
    {
        float k = Theme.S, h = 30 * k; var dl = ImGui.GetWindowDrawList(); dl.AddRectFilled(default, new(w, h), Theme.X(0, .55f)); dl.AddLine(new(0, h), new(w, h), Theme.U(Theme.F.Line, .7f)); float lw = 34 * k, lh = lw * _logoH / _logoW; dl.AddImage(_logo, new(8 * k, (h - lh) / 2), new(8 * k + lw, (h + lh) / 2)); W.Fit(dl, Theme.Page, new(48 * k, 0), 70 * k, h, 0xFFFFFFFF, "RAXA"); float x = 112 * k;
        void Menu(string id, string t, Action body)
        {
            var s = W.V(W.Up(t)); float mw = W.WidthOf(Theme.Bold, s, .8f * k) + 20 * k; ImGui.SetCursorPos(new(x, 0)); ImGui.InvisibleButton("##m" + id, new(mw, h)); W.Seen["m:" + id] = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax()); bool hot = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenBlockedByPopup); if (ImGui.IsItemClicked() || hot && _menu != null && _menu != id) { ImGui.OpenPopup("##p" + id); _menu = id; } bool open = ImGui.IsPopupOpen("##p" + id); if (hot || open) dl.AddRectFilled(new(x, 2 * k), new(x + mw, h - 2 * k), Theme.U(Theme.F.Cursor)); W.Fit(dl, Theme.Bold, new(x + 10 * k, 0), mw - 18 * k, h, 0xFFFFFFFF, s); DarkMenus(); ImGui.SetNextWindowPos(new(x, h)); if (ImGui.BeginPopup("##p" + id)) { body(); ImGui.EndPopup(); } else if (_menu == id) _menu = null; DarkMenusEnd(); x += mw;
        }
        string K(string unity, string blender) => BlenderKeys ? blender : unity; var d = Doc; bool has = d != null, some = has && Sel.Ids.Count > 0;
        Menu("file", L("File"), () =>
        {
            if (M(L("New map ..."), "Ctrl+N")) NewDialog(); if (M(L("Open ..."), "Ctrl+O")) PickOpen(); if (Sub(L("Opened lately"), Set.Recent.Count > 0)) { foreach (var r in Set.Recent.Take(10).ToList()) if (ImGui.MenuItem(System.IO.Path.GetFileName(r.TrimEnd('/', '\\')) + "##" + r)) OpenAny(r); ImGui.EndMenu(); } ImGui.Separator(); if (M(L("Import ..."), "Ctrl+I")) PickImport(); if (M(L("Import a folder ..."))) Pick(L("Import a folder"), Need.Folder, ImportFrom); ImGui.Separator(); if (M(L("Save"), "Ctrl+S", has)) SaveProject(false); if (M(L("Save as ..."), "Ctrl+Shift+S", has)) SaveProject(true); if (M(L("Save for Blender ..."), "", has)) PickModel(); ImGui.Separator(); if (M(L("Export the stage ..."), "Ctrl+E", has)) ExportDialog(); if (M(L("Try it in PPSSPP ..."), "", d?.Base != null)) TryGame(); if (M(L("Make a single player stage from it ..."), "", has && !Solo)) SoloDialog(); ImGui.Separator(); if (M(L("Close the map"), "", has)) Guard(() => { Doc = null; Theme.Game = 2; }); if (M(L("Quit"))) unsafe { OpenTK.Windowing.GraphicsLibraryFramework.GLFW.SetWindowShouldClose(_w.WindowPtr, true); if (Doc is { Unsaved: true }) { OpenTK.Windowing.GraphicsLibraryFramework.GLFW.SetWindowShouldClose(_w.WindowPtr, false); AskQuit(); } else _quit = true; }
        });
        Menu("edit", L("Edit"), () =>
        {
            if (M(L("Undo") + (d?.UndoName is { Length: > 0 } u ? ": " + u : ""), "Ctrl+Z", d?.UndoName != null)) Undo(); if (M(L("Redo") + (d?.RedoName is { Length: > 0 } r ? ": " + r : ""), "Ctrl+Y", d?.RedoName != null)) Redo(); ImGui.Separator(); if (M(L("Duplicate"), K("Ctrl+D", "Shift+D"), some)) Duplicate(); if (M(L("Delete"), K("Del", "X"), some)) DeleteSel(); if (M(L("Hide or show"), "H", some)) HideSel(); if (M(L("Show everything"), "Alt+H", has)) ShowAll(); ImGui.Separator(); if (M(L("Choose all"), K("Ctrl+A", "A"), has)) SelectAll(); if (M(L("Choose nothing"), "Esc", some)) { Sel.InFaces = false; Sel.Clear(); } if (M(L("Single faces"), "Tab", has && Step is Step.Model or Step.Pictures or Step.Collision, Sel.InFaces)) ToggleFaces(); ImGui.Separator(); if (M(L("Settings ..."))) _settings = true;
        });
        if (has)
        {
            Menu("add", L("Add"), () =>
            {
                if (Sub(L("Block"))) { foreach (var s in Enum.GetValues<ShapeKind>()) if (M(ShapeTitle(s))) { Go(Step.Model); Shape = ShapeSpec.Default(s); UseTool(Tool.Shape); } ImGui.EndMenu(); } if (M(L("Picture ..."))) Pick(L("Add a picture"), Need.File, p => AddPicture(p), "", PictureFile.Endings); if (M(L("Object of the script ..."))) { Go(Step.Effects); _lowTab = 1; _low3 = true; } ImGui.Separator(); void P(string t, Step s, Tool tool) { if (M(t)) { Go(s); UseTool(tool); } } P(L("Railing"), Step.Moves, Tool.Rail); P(L("Ledge"), Step.Moves, Tool.Ledge); P(L("Ladder"), Step.Moves, Tool.Ladder); P(L("Wall corner"), Step.Moves, Tool.Corner); P(L("Collision face"), Step.Collision, Tool.ColQuad); if (Sub(L("Zone"))) { for (int i = 0; i < ZoneKind.Known.Length; i++) if (M(L(ZoneTitle(ZoneKind.Known[i].key)))) { Go(Step.Zones); ZoneType = i; UseTool(Tool.Zone); } ImGui.EndMenu(); } ImGui.Separator(); if (Sub(L("Lamp"))) { foreach (var q in new[] { LightKind.Lamp, LightKind.Spot, LightKind.Tube, LightKind.Shade }) if (M(L(LampTitle(q)))) { Go(Step.Light); LampKind = q; UseTool(Tool.Lamp); } ImGui.EndMenu(); } if (M(L("Sky from a picture ..."))) PickSky();
            });
            Menu("view", L("View"), () =>
            {
                var v = View; if (M(L("From above"), "Num 7")) LookFrom(Cam.Yaw, 89.9f); if (M(L("From the front"), "Num 1")) LookFrom(0, 0); if (M(L("From the right"), "Num 3")) LookFrom(90, 0); if (M(L("With perspective"), "Num 5", true, !Cam.Flat)) Cam.Flat = !Cam.Flat; if (M(L("Show the choice, or everything"), "F")) FrameSel(); ImGui.Separator(); if (Sub(L("Look"))) { if (M(L("As in the game"), "", true, v.Shade == Shade.Game)) v.Shade = Shade.Game; if (M(L("Bright, without lamps"), "", true, v.Shade == Shade.Bright)) v.Shade = Shade.Bright; if (M(L("Shape only"), "", true, v.Shade == Shade.Plain)) v.Shade = Shade.Plain; ImGui.EndMenu(); } if (M(L("Edges of the faces"), "Z", true, v.Wire)) v.Wire = !v.Wire; if (M(L("Grid"), "", true, v.Grid)) v.Grid = !v.Grid; if (M(L("Move in steps"), "", true, Snapping)) { Snapping = !Snapping; Snap = 250; } if (Sub(L("Show"))) { Layers(); ImGui.EndMenu(); } ImGui.Separator(); if (M(L("Files below the view"), "", true, _low3)) _low3 = !_low3; if (M(L("Dark panels"), "", true, Set.Night)) SetNight(!Set.Night); if (M(L("Normal arrangement"))) { _leftW = 250; _rightW = 348; _lowH = 150; _low3 = true; }
            });
            Menu("tools", L("Tools"), () =>
            {
                if (M(L("Make collision for everything"))) { Go(Step.Collision); MakeCollision(); } if (M(L("Find railings and ledges"))) { Go(Step.Moves); FindCatches(); } if (M(L("Find wall corners"))) { Go(Step.Moves); FindCorners(); } if (M(L("Suggest a layout for the spawns"))) { Go(Step.Spawns); SuggestPlaces(); } if (M(L("Put the spawns on the floor"))) { Go(Step.Spawns); DropPlaces(); } if (M(L("Draw the mini map"))) { Go(Step.Finish); DrawMiniMap(); } ImGui.Separator(); if (M(L("Stage script ..."), "", d!.Base is { } b && b.Scripts.Count > 0)) { _scriptOpen = true; _sections.Clear(); _scriptErr = null; } if (M(L("Check the map"), "F6")) { Go(Step.Finish); CheckMap(); } if (M(L("Walk on the map"), "F5")) StartWalk();
            });
        }
        Menu("help", L("Help"), () => { if (M(L("First steps"), "F1")) { _help = true; _helpAt = 0; } if (M(L("Mouse and view"))) { _help = true; _helpAt = 1; } if (M(L("Keys"))) { _help = true; _helpAt = 2; } if (M(L("Messages"))) _logOpen = true; ImGui.Separator(); if (M(L("RAXA on GitHub"))) Browse("https://github.com/snakeswiss/raxa"); if (M(L("About RAXA"))) { _help = true; _helpAt = 12; } });
        // map name in the middle, SaveMGO and language on the right
        float sw = 74 * k, sh = sw * _smgoH / _smgoW; dl.AddImage(_smgo, new(w - sw - 10 * k, (h - sh) / 2), new(w - 10 * k, (h + sh) / 2), default, Vector2.One, Theme.X(0xFFFFFF, .75f)); float rx = w - sw - 24 * k; var ln = Loc.All.First(a => a.code == Loc.Code).code.ToUpperInvariant(); ImGui.SetCursorPos(new(rx - 40 * k, 0)); if (ImGui.InvisibleButton("##lang", new(40 * k, h))) ImGui.OpenPopup("##langs"); W.Seen["Lang"] = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax()); W.Tip(L("Language"), L("Language")); if (ImGui.IsItemHovered()) dl.AddRectFilled(new(rx - 40 * k, 2 * k), new(rx, h - 2 * k), Theme.U(Theme.F.Cursor)); W.Fit(dl, Theme.Small, new(rx - 40 * k, 0), 40 * k, h, Theme.U(Theme.F.Dim), ln, .5f); DarkMenus(); ImGui.SetNextWindowPos(new(rx - 110 * k, h)); if (ImGui.BeginPopup("##langs")) { foreach (var (c, n) in Loc.All) { if (ImGui.MenuItem(LangName(c, n) + "##" + c, "", c == Loc.Code)) Later(() => SetLang(c)); W.Seen["lang:" + c] = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax()); } ImGui.EndPopup(); } DarkMenusEnd();
        if (has) { float room = rx - 60 * k - x; if (room > 120 * k) { var t = d!.Title + (d.Unsaved ? " *" : ""); float tw = MathF.Min(room - 60 * k, W.WidthOf(Theme.Bold, t) + 4), cx = MathF.Max(x + 20 * k, MathF.Min((w - tw) / 2, rx - 60 * k - tw)); Skin.Chip(dl, new(cx - 52 * k, 7 * k), new(cx - 8 * k, h - 7 * k), GameOf(d.Base)); W.Fit(dl, Theme.Bold, new(cx, 0), tw + 4, h, 0xFFFFFFFF, t, 0, false); } } return h;
    }
    string? _menu;
    void SetNight(bool n) { Set.Night = Theme.Night = n; Set.Save(); Theme.Style(); ImGui.GetStyle().ScaleAllSizes(Theme.S); }
    void ShowAll() => Edit(L("Show everything"), () => { var q = Doc!.Dirty; foreach (var i in Doc.Items.Where(i => i.Hidden).ToList()) Doc.Own<Item>(i.Id)!.Hidden = false; Doc.Dirty = q; });
    void LookFrom(float yaw, float pitch) { var b = Sel.Ids.Count > 0 ? Chosen.Aggregate(Core.Box.Empty, (q, i) => { q.Add(i.Bounds()); return q; }) : Middle(Doc!); Cam.Frame(b, yaw, pitch); }
    void PickModel() => Pick(L("Save for Blender ..."), Need.Save, SaveModel, Doc!.Title + ".glb", [".glb", ".fbx", ".obj"]);
    void PickSky() => Pick(L("Sky from a picture ..."), Need.File, p => Try(() => { Go(Step.Light); MakeSky(PictureFile.Read(p), System.IO.Path.GetFileNameWithoutExtension(p)); }), "", PictureFile.Endings);
    static void Browse(string url) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { } }

    // ---------------------------------------------------------------- the nine steps
    void StepTabs(Vector2 p, Vector2 s)
    {
        float k = Theme.S, g = 2 * k, x = p.X + 6 * k, room = s.X - 12 * k; var dl = ImGui.GetWindowDrawList(); var names = Enum.GetValues<Step>().Select((q, i) => (i + 1) + ". " + W.V(W.Up(StepTitle(q)))).ToArray(); var f = Theme.Bold; float need = names.Sum(n => W.WidthOf(f, n, .8f * k) + 20 * k + g); if (need > room) f = Theme.Small; need = names.Sum(n => W.WidthOf(f, n) + 14 * k + g); float extra = (room - need) / 9;
        for (int i = 0; i < 9; i++) { float w = MathF.Floor(W.WidthOf(f, names[i]) + 14 * k + extra); var a = new Vector2(x, p.Y + 4 * k); var b = a + new Vector2(w, s.Y - 4 * k); ImGui.SetCursorPos(a); bool hit = ImGui.InvisibleButton("##step" + i, b - a), on = (int)Step == i, hov = ImGui.IsItemHovered(); W.Seen["step" + i] = (a, b); if (hit) Go((Step)i); if (hov) W.SetHelp(StepTitle((Step)i), StepHelp((Step)i)); dl.AddRectFilled(a, b, on ? Theme.U(Theme.Accent) : hov ? Theme.X(0x7A7A7A) : Theme.X(0x4A4D45, .92f)); if (!on) W.Hatch(dl, new(b.X - w * .3f, a.Y), b, Theme.X(0xFFFFFF, .05f)); W.Fit(dl, f, new(a.X + 5 * k, a.Y), w - 10 * k, b.Y - a.Y, on || hov ? 0xFFFFFFFF : Theme.X(0xE0E3D8), names[i], .5f); x += w + g; }
    }

    // ---------------------------------------------------------------- over the view
    void ToolStrip(Vector2 p)
    {
        float k = Theme.S, b = 32 * k; var a = p + new Vector2(8, 8) * k; var dl = ImGui.GetWindowDrawList(); dl.AddRectFilled(a - new Vector2(3) * k, a + new Vector2(b + 3 * k, 6 * (b + 3 * k) + 6 * k), Theme.X(0x10140C, .82f)); ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(3, 3) * k); ImGui.SetCursorScreenPos(a); ImGui.BeginGroup(); string K(string u, string bl) => "  " + (BlenderKeys ? bl : u);
        if (W.Icon("Select", Ico.Select, L("Choose") + K("Q", "Q"), _tool == Tool.Select, b)) UseTool(Tool.Select); if (W.Icon("Move", Ico.Move, L("Move") + K("W", "G"), _tool == Tool.Move, b)) UseTool(Tool.Move); if (W.Icon("Turn", Ico.Rotate, L("Turn") + K("E", "R"), _tool == Tool.Turn, b)) UseTool(Tool.Turn); if (W.Icon("Scale", Ico.Scale, L("Scale") + K("R", "S"), _tool == Tool.Scale, b)) UseTool(Tool.Scale); if (W.Icon("Faces", Ico.Faces, L("Single faces") + "  Tab", Sel.InFaces, b, Step is Step.Model or Step.Pictures or Step.Collision)) ToggleFaces(); W.Gap(1); if (W.Icon("Walk", Ico.Walk, L("Walk on the map") + "  F5", false, b)) StartWalk(); ImGui.EndGroup(); ImGui.PopStyleVar();
    }

    void ViewStrip(Vector2 p, Vector2 s)
    {
        float k = Theme.S, b = 27 * k; var v = View; var l = new List<(string id, Ico i, string tip, bool on, Action go)> { ("vFocus", Ico.Focus, L("Show the choice, or everything") + "  F", false, FrameSel), ("vSnap", Ico.Magnet, L("Move in steps") + "  " + L("Steps of 0.25 m when moving, 15 degrees when turning"), Snapping, () => { Snapping = !Snapping; Snap = 250; }), ("vShade", Ico.Lamp, L("Look") + "  " + (v.Shade switch { Shade.Game => L("As in the game"), Shade.Bright => L("Bright, without lamps"), _ => L("Shape only") }), v.Shade == Shade.Game, () => v.Shade = (Shade)(((int)v.Shade + 1) % 3)), ("vWire", Ico.Wire, L("Edges of the faces") + "  Z", v.Wire, () => v.Wire = !v.Wire), ("vGrid", Ico.Grid, L("Grid"), v.Grid, () => v.Grid = !v.Grid), ("vLayers", Ico.Eye, L("Show") + "  " + L("What the view shows"), false, () => ImGui.OpenPopup("##layers")) };
        float w = l.Count * (b + 2 * k); var a = p + new Vector2(s.X - w - 100 * k, 8 * k); ImGui.GetWindowDrawList().AddRectFilled(a - new Vector2(3) * k, a + new Vector2(w + k, b + 3 * k), Theme.X(0x10140C, .82f)); ImGui.SetCursorScreenPos(a); foreach (var (id, i, tip, on, go) in l) { if (W.Icon(id, i, tip, on, b)) go(); ImGui.SameLine(0, 2 * k); } ImGui.NewLine(); DarkMenus(); if (ImGui.BeginPopup("##layers")) { Layers(); ImGui.EndPopup(); } DarkMenusEnd();
    }
    void Layers() { var v = View; bool C(string t, bool x) => M(t, "", true, x) ? !x : x; ImGui.PushItemFlag(ImGuiItemFlags.AutoClosePopups, false); v.Model = C(L("Model"), v.Model); v.Props = C(L("Objects"), v.Props); v.Sky = C(L("Sky"), v.Sky); v.Collision = C(L("Collision"), v.Collision); v.Moves = C(L("Railings, ledges, ladders"), v.Moves); v.Corners = C(L("Wall corners"), v.Corners); v.Zones = C(L("Zones"), v.Zones); v.Places = C(L("Spawns and goals"), v.Places); v.Lights = C(L("Lamps"), v.Lights); ImGui.Separator(); v.Fog = C(L("Fog"), v.Fog); v.Labels = C(L("Names"), v.Labels); if (Solo) v.Play = C(L("Patrols, dogs and cameras move"), v.Play); v.OneSide = C(L("Faces from the front only, as in the game"), v.OneSide); ImGui.PopItemFlag(); }

    /// <summary>The three axes in the corner; a click looks along one.</summary>
    void Compass(Vector2 p, Vector2 s)
    {
        float k = Theme.S, r = 32 * k; var c = p + new Vector2(s.X - 48 * k, 48 * k); var dl = ImGui.GetWindowDrawList(); var m = ImGui.GetIO().MousePos; dl.AddCircleFilled(c, r + 12 * k, Theme.X(0x10140C, Vector2.Distance(m, c) < r + 12 * k ? .7f : .42f), 40); var ends = new List<(float z, Vector2 q, int ax, int sg)>(); for (int i = 0; i < 3; i++) for (int g = -1; g <= 1; g += 2) { var v = new Vector3(i == 0 ? g : 0, i == 1 ? g : 0, i == 2 ? g : 0); ends.Add((Vector3.Dot(v, Cam.Dir), c + new Vector2(Vector3.Dot(v, Cam.Right), -Vector3.Dot(v, Cam.Up)) * r, i, g)); }
        foreach (var (z, q, ax, sg) in ends.OrderByDescending(e => e.z)) { var col = AxC[ax]; float a = z > .3f ? .45f : 1; bool hot = Vector2.Distance(m, q) < 9 * k; if (sg > 0) { dl.AddLine(c, q, Theme.U(col, a), 2.4f * k); dl.AddCircleFilled(q, 8 * k, hot ? 0xFFFFFFFF : Theme.U(col, a)); W.Fit(dl, Theme.Small, q - new Vector2(8, 8) * k, 16 * k, 16 * k, Theme.X(0x101010), "XYZ"[ax].ToString(), .5f, false); } else dl.AddCircleFilled(q, 5 * k, hot ? 0xFFFFFFFF : Theme.U(col, a * .5f)); if (hot && ImGui.IsMouseClicked(ImGuiMouseButton.Left)) { if (ax == 1) LookFrom(Cam.Yaw, 89.9f * sg); else LookFrom(ax == 0 ? 90 * sg : sg > 0 ? 0 : 180, 0); } } ImGui.SetCursorScreenPos(c - new Vector2(r + 12 * k)); ImGui.InvisibleButton("##compass", new(2 * r + 24 * k, 2 * r + 24 * k)); W.Tip(L("Click an axis to look along it."), L("Direction of the view")); if (Cam.Flat) W.Fit(dl, Theme.Small, new(c.X - 40 * k, c.Y + r + 12 * k), 80 * k, 16 * k, 0xFFFFFFFF, W.V(L("FLAT")), .5f);
    }

    string ToolText() => _tool switch
    {
        Tool.Soldier => L("Click where the soldier stands. He looks the way you look now. Esc ends it."), Tool.Gear => _gear?.Kind is ThingKind.Camera or ThingKind.GunCamera ? L("Click on a wall, about 2.5 m up. Esc ends it.") : L("Click where it goes. Esc ends it."), Tool.Stop => L("Click one stop after the other on the ground. Esc ends it."), Tool.Shape => L("Click where the block goes. Shift keeps the tool. Esc ends it."), Tool.Zone or Tool.Lamp or Tool.Prop => L("Click where it goes. Shift keeps the tool. Esc ends it."), Tool.Rail => _clicks.Count == 0 ? L("Click one end of the railing, at its foot or on its bar.") : L("Now click the other end."), Tool.Ledge => _clicks.Count == 0 ? L("Click one end of the edge that players hang from.") : L("Now click the other end."), Tool.Ladder => L("Click the wall that the ladder stands against."), Tool.Corner => L("Click a wall near the end that players look round."),
        Tool.Place => Chosen.FirstOrDefault() is PlaceObj q ? L("Click where this goes: {0}", PlaceTitle(q)) : L("Choose a spawn or goal in the list first."), Tool.ColQuad => L("Click the four corners of the new face, one after the other. ({0} of 4)", _clicks.Count), _ => Sel.InFaces ? L("Click faces; Shift adds. A double click takes everything that hangs together. Tab leaves the faces.") : MouseText(),
    };
    string MouseText() => BlenderKeys ? L("Middle button: turn round, with Shift: slide. Wheel: closer. Right button: look, with W A S D: fly. Left button: choose.") : L("Right button: look, with W A S D: fly. Middle button: slide. Wheel: closer. Drag or Alt and left button: turn round. Left button: choose.");
    /// <summary>What the tool waits for, on a red bar.</summary>
    void Prompt(Vector2 p, Vector2 s) { if (_tool is Tool.Select or Tool.Move or Tool.Turn or Tool.Scale) return; float k = Theme.S; var t = W.V(ToolText()); float w = MathF.Min(s.X - 40 * k, W.WidthOf(Theme.Bold, t, .8f * k) + 28 * k); var a = p + new Vector2((s.X - w) / 2, s.Y - 44 * k); var dl = ImGui.GetWindowDrawList(); dl.AddRectFilled(a, a + new Vector2(w, 28 * k), Theme.U(Theme.Accent, .94f)); W.Brackets(dl, a - new Vector2(4, 3) * k, a + new Vector2(w + 4 * k, 31 * k), Theme.U(Theme.F.Bracket)); W.Fit(dl, Theme.Bold, a + new Vector2(12 * k, 0), w - 22 * k, 28 * k, 0xFFFFFFFF, t, .5f); }

    void ContextMenu()
    {
        if (_ctx) { _ctx = false; ImGui.OpenPopup("##ctx"); } DarkMenus(); if (ImGui.BeginPopup("##ctx"))
        {
            bool some = Sel.Ids.Count > 0; string K(string u, string b) => BlenderKeys ? b : u; if (some) { W.Label(Sel.Ids.Count == 1 ? Title(Chosen.First()) : L("{0} things", Sel.Ids.Count), Theme.Yellow, Theme.Small); ImGui.Separator(); } if (M(L("Show the choice, or everything"), "F")) FrameSel(); if (M(L("Duplicate"), K("Ctrl+D", "Shift+D"), some)) Duplicate(); if (M(L("Delete"), K("Del", "X"), some)) DeleteSel(); if (M(L("Hide or show"), "H", some)) HideSel(); if (M(L("Single faces"), "Tab", Step is Step.Model or Step.Pictures or Step.Collision, Sel.InFaces)) ToggleFaces(); ImGui.Separator(); if (M(L("Walk from here"))) { _walkAt = Hit(_ctxAt, true)?.p; StartWalk(); } ImGui.EndPopup();
        } DarkMenusEnd();
    }
    bool _ctx; Vector2 _ctxAt; V3? _walkAt;

    // ---------------------------------------------------------------- files below the view
    (string kind, uint code, string name)? _drag;
    void Browser(Vector2 p, Vector2 s)
    {
        float k = Theme.S, st = 24 * k; var dl = ImGui.GetWindowDrawList(); Skin.Panel(dl, p, p + s); dl.AddRectFilled(p, new(p.X + s.X, p.Y + st), Theme.U(Theme.Strip)); W.Hatch(dl, new(p.X + s.X * .45f, p.Y), new(p.X + s.X, p.Y + st), Theme.X(0xFFFFFF, .07f)); float x = p.X; string[] names = [L("Pictures"), L("Objects"), L("Messages"), L("Mission")]; if (Doc!.Mission == null && _lowTab == 3) _lowTab = 0; foreach (int i in Doc.Mission != null ? new[] { 3, 0, 1, 2 } : [0, 1, 2]) { var t = W.V(W.Up(names[i])); float w = W.WidthOf(Theme.Small, t, .8f * k) + 24 * k; ImGui.SetCursorPos(new(x, p.Y)); if (ImGui.InvisibleButton("##tab" + i, new(w, st))) { _low3 = !(_low3 && _lowTab == i); _lowTab = i; } W.Seen["tab" + i] = (new(x, p.Y), new(x + w, p.Y + st)); if (_lowTab == i && _low3 || ImGui.IsItemHovered()) dl.AddRectFilled(new(x, p.Y), new(x + w, p.Y + st), Theme.U(Theme.Accent, _lowTab == i && _low3 ? 1 : .6f)); W.Fit(dl, Theme.Small, new(x + 12 * k, p.Y), w - 20 * k, st, 0xFFFFFFFF, t); x += w; }
        ImGui.SetCursorPos(new(p.X + s.X - 30 * k, p.Y)); if (ImGui.InvisibleButton("##fold", new(30 * k, st))) _low3 = !_low3; W.Tip(L("Files below the view"), L("Show")); { var c = new Vector2(p.X + s.X - 15 * k, p.Y + st / 2); float q = _low3 ? 1 : -1; dl.AddTriangleFilled(c + new Vector2(-5 * k, -3 * k * q), c + new Vector2(5 * k, -3 * k * q), c + new Vector2(0, 4 * k * q), 0xFFFFFFFF); } if (!_low3) return;
        if (_lowTab == 0) { ImGui.SetCursorPos(new(p.X + s.X - 220 * k, p.Y + 2 * k)); ImGui.BeginChild("##bs", new(180 * k, st - 3 * k)); ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, new Vector2(6, 1) * k); W.Search("##bsq", ref _picSearch, true); ImGui.PopStyleVar(); ImGui.EndChild(); }
        ImGui.SetCursorPos(p + new Vector2(6 * k, st + 5 * k)); ImGui.BeginChild("##low" + _lowTab, new(s.X - 10 * k, s.Y - st - 8 * k), ImGuiChildFlags.None, ImGuiWindowFlags.NoNav); if (_lowTab == 0) PictureCells(true); else if (_lowTab == 1) ObjectCells(); else if (_lowTab == 3) CastCells(); else for (int i = Log.Count - 1; i >= 0; i--) W.Para(Log[i].t, 0, Log[i].g == Grade.Info ? Theme.Text : GradeColor(Log[i].g)); ImGui.EndChild();
    }

    void ObjectCells()
    {
        var d = Doc!; float k = Theme.S, w = 176 * k; int n = Math.Max(1, (int)(W.Width / w)), i = 0; var l = new List<string>(); if (d.Base != null) l.AddRange(d.Base.All().Where(f => f.name.EndsWith(".mdp") && f.name != d.Base.LevelName).Select(f => f.name[..^4]).Order()); l.AddRange(d.All<MeshObj>().Where(m => m.Role == Role.Prop && m.Model != null && d.Base?.Has(m.Model + ".mdp") != true).Select(m => m.Model!).Distinct()); if (l.Count == 0) { W.Hint(L("The base stage has no objects of its own. Import a model and use it as an object placed by the script.")); return; }
        if (ImGui.BeginTable("##oc", n)) { foreach (var m in l) { ImGui.TableNextColumn(); if (W.Line("o" + m, m, PropModel == m && _tool == Tool.Prop, null, false, null, 0, 24, 0, null, true, true)) { Go(Step.Effects); PropModel = m; UseTool(Tool.Prop); } if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left, 6)) _drag = ("object", 0, m); W.Tip(L("Click, then click in the view: or drag it into the view."), m); i++; } ImGui.EndTable(); }
    }

    /// <summary>A picture or an object pulled from the files into the view.</summary>
    void Dragging()
    {
        if (_drag is not { } g) return; var m = ImGui.GetIO().MousePos; bool inside = m.X > _vp.X && m.Y > _vp.Y && m.X < _vp.X + _vs.X && m.Y < _vp.Y + _vs.Y; var dl = ImGui.GetForegroundDrawList(); float k = Theme.S; if (g.kind == "picture" && Doc!.Textures.ContainsKey(g.code)) dl.AddImage(Scene.Icon(Doc, g.code), m + new Vector2(10, 10) * k, m + new Vector2(58, 58) * k, default, Vector2.One, Theme.X(0xFFFFFF, inside ? 1 : .6f)); else { float w = W.WidthOf(Theme.Bold, g.name) + 16 * k; dl.AddRectFilled(m + new Vector2(12, 10) * k, m + new Vector2(12 * k + w, 34 * k), Theme.U(Theme.Accent, .9f)); W.Fit(dl, Theme.Bold, m + new Vector2(20 * k, 10 * k), w, 24 * k, 0xFFFFFFFF, g.name, 0, false); }
        if (ImGui.IsMouseDown(ImGuiMouseButton.Left)) return; _drag = null; if (g.kind == "cast") { if (inside && Hit(m - _vp, true) is { } c) Click(Snapping && Snap > 0 ? SnapTo(c.p) : c.p, c.n, c.item); UseTool(Tool.Select); return; } if (!inside) return; if (g.kind == "object") { if (Hit(m - _vp, true) is { } h) { PropModel = g.name; Go(Step.Effects); PutProp(h.p); } } else if (Hit(m - _vp, false, Meshes) is { } f) PaintOn(f.item, f.face, g.code);
    }
    /// <summary>Gives a picture to the chosen faces, or to the connected faces that share the picture under the mouse.</summary>
    public void PaintOn(int item, int face, uint code)
    {
        if (Doc!.Find(item) is not MeshObj m || face >= m.Mesh.Count) return; HashSet<int> l; if (Sel.InFaces && Sel.One == item && Sel.Faces.Contains(face)) l = [.. Sel.Faces]; else { uint old = m.Mesh.Tex[face]; l = Grown(m.Mesh, face, t => m.Mesh.Tex[t] == old); } bool holes = Doc.Textures[code].Pic.HasHoles; Edit(L("Picture"), () => { var x = Doc.Own<MeshObj>(item)!; x.Mesh = m.Mesh.Clone(); x.Original = false; foreach (var t in l) { x.Mesh.Tex[t] = code; x.Mesh.Mode[t] = holes ? x.Mesh.Mode[t] | Draw.Cutout : x.Mesh.Mode[t] & ~Draw.Cutout; } }); Say(L("Faces with the new picture: {0}", l.Count), Grade.Good);
    }
    static HashSet<int> Grown(Soup s, int from, Func<int, bool> ok)
    {
        static (int, int, int) Q(Vector3 p) => ((int)MathF.Round(p.X), (int)MathF.Round(p.Y), (int)MathF.Round(p.Z)); var at = new Dictionary<(int, int, int), List<int>>(); for (int t = 0; t < s.Count; t++) if (ok(t)) for (int k = 0; k < 3; k++) { var q = Q(s.P[3 * t + k]); if (!at.TryGetValue(q, out var l)) at[q] = l = []; l.Add(t); } var r = new HashSet<int> { from }; var go = new Queue<int>(); go.Enqueue(from); while (go.TryDequeue(out int t)) for (int k = 0; k < 3; k++) if (at.TryGetValue(Q(s.P[3 * t + k]), out var l)) foreach (var n in l) if (r.Add(n)) go.Enqueue(n); return r;
    }

    // ---------------------------------------------------------------- help line
    void HelpLine(Vector2 p, Vector2 s)
    {
        float k = Theme.S; var dl = ImGui.GetWindowDrawList(); var b = p + s; dl.AddRectFilled(p, b, Theme.U(Theme.Help)); dl.AddLine(p, new(b.X, p.Y), Theme.X(0xFFFFFF, .4f), 2 * k); string t = W.HelpTitle, x = W.HelpText; if (x.Length == 0) { t = _tool is Tool.Select or Tool.Move or Tool.Turn or Tool.Scale ? StepTitle(Step) : L("Tool"); x = ToolText(); } float info = MathF.Min(s.X * .34f, 470 * k), mem = MemoryGauge(new(b.X - info - 14 * k, p.Y), s.Y); uint white = 0xFFFFFFFF; W.Fit(dl, Theme.Small, p + new Vector2(14 * k, 4 * k), s.X - info - mem - 40 * k, 16 * k, white, W.V(W.Up(t))); W.Fit(dl, Theme.Body, p + new Vector2(14 * k, 20 * k), s.X - info - mem - 40 * k, 22 * k, Theme.U(Theme.Night ? Theme.Text : Theme.C(0x2A2A2A)), W.V(x.Replace('\n', ' ')), 0, false);
        var d = Doc!; int f = 0, c = 0; foreach (var i in d.Items) { if (i is MeshObj { Role: Role.Level } m) f += m.Mesh.Count; else if (i is ColObj q) c += q.Faces.Count; } var st = $"{L("{0} faces", f)}  /  {L("{0} collision faces", c)}  /  {L("{0} pictures", d.Textures.Count)}  /  {(d.Base == null ? L("no base stage") : d.Base.Module + " " + string.Join(" ", d.Base.Has3).ToUpperInvariant())}"; W.Fit(dl, Theme.Small, new(b.X - info - 14 * k, p.Y + 4 * k), info, 16 * k, white, W.V(st), 1, false);
        bool busy = _jobs.Count > 0; var (lt, lg) = busy ? (_jobs[^1].Name + " ...", Grade.Info) : Log.Count > 0 ? Log[^1] : (L("Ready"), Grade.Good); lt = lt.Split('\n')[0]; float lw = MathF.Min(info - 24 * k, W.WidthOf(Theme.Body, W.V(lt)) + 2); Skin.Light(dl, new(b.X - lw - 26 * k, p.Y + 31 * k), 5 * k, busy ? Theme.Yellow : lg switch { Grade.Error => Theme.C(0xE03030), Grade.Warning => Theme.Yellow, _ => Theme.Green }, busy); W.Fit(dl, Theme.Body, new(b.X - lw - 14 * k, p.Y + 20 * k), lw, 22 * k, Theme.U(Theme.Night ? Theme.Text : Theme.C(0x2A2A2A)), W.V(lt), 1, false); ImGui.SetCursorPos(new(b.X - info, p.Y)); if (ImGui.InvisibleButton("##log", new(info, s.Y))) { _low3 = true; _lowTab = 2; }
    }
    static Vector4 GradeColor(Grade g) => g switch { Grade.Good => Theme.Good, Grade.Info => Theme.Muted, Grade.Warning => Theme.Warm, _ => Theme.Bad };
}
