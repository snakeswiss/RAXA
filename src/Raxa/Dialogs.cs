// SPDX-License-Identifier: GPL-2.0-or-later
using System.Diagnostics;
using System.Numerics;
using ImGuiNET;
using Raxa.Core;
using Raxa.Core.Exchange;
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using Raxa.Ui;

namespace Raxa;

enum Need { File, Folder, Save, Any }

/// <summary>Start screen, file window, questions, settings, help.</summary>
sealed partial class App
{
    bool _settings, _help, _logOpen; Imported? _import; Imported.Options _importOpt = new(); (string text, string a, Action ga, string? b, Action? gb)? _ask; bool AnyDialog => _pick != null || _new != null || _import != null || _export != null || _ask != null || _settings || _help || _logOpen || _jobs.Any(j => j.Block);

    public void Ask(string text, string a, Action ga, string? b = null, Action? gb = null) => _ask = (text, a, ga, b, gb);

    // ---------------------------------------------------------------- start
    void Welcome(Vector2 size)
    {
        float k = Theme.S; Theme.Game = 2; Whole("##welcome", size); var dl = ImGui.GetWindowDrawList(); Skin.Backdrop(dl, default, size); float top = MenuBar(size.X), foot = 46 * k, x = MathF.Max(40 * k, (size.X - 1180 * k) / 2), lw = 330 * k; float y = top + MathF.Max(24 * k, (size.Y - top - foot - 620 * k) * .4f);
        // name and menu on the left
        float iw = 210 * k, ih = iw * _logoH / _logoW; dl.AddImage(_logo, new(x + 4 * k, y), new(x + 4 * k + iw, y + ih)); y += ih + 2 * k; dl.AddText(Theme.Huge, Theme.Huge.FontSize, new(x + 6 * k, y), 0xFFFFFFFF, "RAXA"); y += Theme.Huge.FontSize + 2 * k; W.Fit(dl, Theme.Small, new(x + 10 * k, y), lw, 18 * k, Theme.U(Theme.F.Dim), W.V(W.Up(L("Map editor for Portable Ops and Portable Ops Plus")))); y += 40 * k; int n = 0;
        void Row(string id, string t, string help, Action go) { float h = 36 * k; var a = new Vector2(x, y + n++ * 39 * k); var b = a + new Vector2(lw, h); ImGui.SetCursorPos(a); bool r = ImGui.InvisibleButton("##w" + id, b - a), hot = ImGui.IsItemHovered(); W.Seen[id] = (a, b); if (hot) { dl.AddRectFilled(a, b, Theme.U(Theme.F.Cursor)); W.Brackets(dl, a - new Vector2(4, 3) * k, b + new Vector2(4, 3) * k, Theme.U(Theme.F.Bracket)); W.SetHelp(t, help); } dl.AddLine(new(a.X, b.Y + k), new(b.X, b.Y + k), Theme.U(Theme.F.Line, .6f)); W.Fit(dl, Theme.Page, a + new Vector2(10 * k, 0), lw - 20 * k, h, 0xFFFFFFFF, W.V(W.Up(t))); if (r) go(); }
        Row("new", L("New map"), L("On the files of a stage, or from nothing to learn the program."), NewDialog); Row("open", L("Open"), L("A stage folder of MPO or MPO+, a _zar file, or a RAXA project."), PickOpen); Row("import", L("Import"), L("FBX, GLB, OBJ, BLEND, or a map of MGS1, 2, 3, 4 and MGO."), PickImport); Row("settings", L("Settings"), L("Language, keys of Unity or Blender, light or dark panels, other programs."), () => _settings = true); Row("helpme", L("First steps"), L("How a map is made, step by step."), () => { _help = true; _helpAt = 0; });
        // panel on the right: safety copy, last files, language
        float px = x + lw + 50 * k, pw = MathF.Min(size.X - px - 30 * k, 800 * k), py = top + MathF.Max(24 * k, (size.Y - top - foot - 620 * k) * .4f), ph = MathF.Min(size.Y - foot - py - 24 * k, 600 * k); dl.AddRectFilled(new Vector2(px, py) + new Vector2(6) * k, new Vector2(px + pw, py + ph) + new Vector2(6) * k, Theme.X(0, .45f)); Panel("##start", new(px, py), new(pw, ph), "RAXA  /  " + L("Start"), () =>
        {
            if (_crash != null) { W.Head(L("Safety copy")); W.Para(L("There is a safety copy of a map that was not saved."), 0, Theme.Warm); if (W.Btn(L("Open it"), true)) { var c = _crash; _crash = null; Run(L("Opening {0}", "autosave"), _ => ProjectFile.Open(c), d => { d.Path = null; d.SavedRev = -1; Show(d); }, true); } W.Same(); if (W.Btn(L("Forget it"))) { try { File.Delete(_crash!); } catch (IOException) { } _crash = null; } }
            W.Head(L("Opened lately")); if (Set.Recent.Count == 0) W.Hint(L("Nothing yet. Open a stage folder or begin a new map.")); ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, default(Vector2)); foreach (var r in Set.Recent.Take(9).ToList()) { bool there = File.Exists(r) || Directory.Exists(r); var nm = System.IO.Path.GetFileName(r.TrimEnd('/', '\\')); if (W.Line("r" + r, nm, false, System.IO.Path.GetDirectoryName(r.TrimEnd('/', '\\')) ?? "", false, null, 0, 27, 0, (d, q, c) => Icons.Draw(d, r.EndsWith(".raxa") ? Ico.File : Ico.Folder, q - new Vector2(1, 8) * k, 16 * k, c), there)) OpenAny(r); } ImGui.PopStyleVar();
            W.Gap(6); W.Head(L("Language")); int cols = pw > 640 * k ? 6 : 4; float w = (W.Width - (cols - 1) * 4 * k) / cols; int m = 0; foreach (var (c, ln) in Loc.All) { if (m++ % cols > 0) ImGui.SameLine(0, 4 * k); LangKey(c, ln, w); }
        });
        float rh = 17 * k, rw = rh * _rciW / _rciH; dl.AddImage(_rci, new(x + 8 * k, size.Y - foot - rh - 16 * k), new(x + 8 * k + rw, size.Y - foot - 16 * k)); W.Fit(dl, Theme.Small, new(x + rw + 24 * k, size.Y - foot - rh - 16 * k), 300 * k, rh, Theme.U(Theme.F.Dim), "RAXA " + typeof(App).Assembly.GetName().Version!.ToString(3) + "   GPL-2.0-or-later", 0, false);
        dl.AddRectFilled(new(0, size.Y - foot), size, Theme.U(Theme.Help)); dl.AddLine(new(0, size.Y - foot), new(size.X, size.Y - foot), Theme.X(0xFFFFFF, .4f), 2 * k); string ht = W.HelpTitle, hx = W.HelpText; if (hx.Length == 0) (ht, hx) = (L("Start"), L("Open one of your stages, or begin a new map.")); W.Fit(dl, Theme.Small, new(14 * k, size.Y - foot + 4 * k), size.X - 28 * k, 16 * k, 0xFFFFFFFF, W.V(W.Up(ht))); W.Fit(dl, Theme.Body, new(14 * k, size.Y - foot + 20 * k), size.X - 28 * k, 22 * k, Theme.U(Theme.Night ? Theme.Text : Theme.C(0x2A2A2A)), W.V(hx), 0, false); ImGui.SetCursorPos(size); ImGui.Dummy(default); ImGui.End();
    }
    void LangKey(string c, string name, float w) { var a = ImGui.GetCursorScreenPos(); var b = a + new Vector2(w, 27 * Theme.S); bool hit = ImGui.InvisibleButton("##lk" + c, b - a), on = Loc.Code == c, hot = ImGui.IsItemHovered(); var dl = ImGui.GetWindowDrawList(); dl.AddRectFilled(a, b, Theme.U(on || hot ? Theme.Accent : Theme.Key, hot && !on ? .8f : 1)); W.Fit(dl, Theme.Bold, a, w, b.Y - a.Y, 0xFFFFFFFF, c == "ar" ? ArabicName : name, .5f, false); W.Seen["lang:" + c] = (a, b); if (hit) Later(() => SetLang(c)); }

    /// <summary>Without the empty border.</summary>
    static Picture Trim(Picture p) { int x0 = p.W, y0 = p.H, x1 = 0, y1 = 0; for (int y = 0; y < p.H; y++) for (int x = 0; x < p.W; x++) if (p.Rgba[4 * (y * p.W + x) + 3] > 12) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); } int w = x1 - x0 + 1, h = y1 - y0 + 1; var o = new byte[4 * w * h]; for (int y = 0; y < h; y++) Buffer.BlockCopy(p.Rgba, 4 * ((y + y0) * p.W + x0), o, 4 * w * y, 4 * w); return new Picture(w, h, o); }

    // ---------------------------------------------------------------- windows
    /// <summary>A window in the look of the panel: strip, title, rows.</summary>
    bool Dialog(string title, Vector2 size, float w, float h, ref bool open)
    {
        float k = Theme.S; W.InDialog = true; ImGui.SetNextWindowPos(size / 2, ImGuiCond.Always, new(.5f)); w = MathF.Min(w * k, size.X - 30); ImGui.SetNextWindowSize(new(w, h > 0 ? MathF.Min(h * k, size.Y - 30) : 0)); ImGui.OpenPopup("###dlg" + title); ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(16 * k, 0)); bool r = ImGui.BeginPopupModal("###dlg" + title, ref open, ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoMove | (h > 0 ? ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse : ImGuiWindowFlags.AlwaysAutoResize)); ImGui.PopStyleVar(); if (!r) return false; var dl = ImGui.GetWindowDrawList(); var a = ImGui.GetWindowPos(); var b = a + ImGui.GetWindowSize(); float st = 26 * k; Skin.Panel(dl, a, b); Skin.Strip(dl, a, new(b.X, a.Y + st), title, 30 * k); dl.AddRect(a, b, Theme.U(Theme.F.Bracket), 0, ImDrawFlags.None, 2 * k); ImGui.SetCursorScreenPos(new(b.X - 30 * k, a.Y)); if (ImGui.InvisibleButton("##x", new(28 * k, st))) open = false; W.Seen["closewindow"] = (new(b.X - 30 * k, a.Y), new(b.X, a.Y + st)); if (ImGui.IsItemHovered()) dl.AddRectFilled(new(b.X - 30 * k, a.Y), new(b.X, a.Y + st), Theme.U(Theme.Accent)); W.Cross(dl, new(b.X - 15 * k, a.Y + st / 2), 5 * k, 0xFFFFFFFF, 2.2f * k);
        if (ImGui.IsKeyPressed(ImGuiKey.Escape, false) && !ImGui.IsAnyItemActive()) open = false; ImGui.SetCursorPos(new(16 * k, st + 6 * k)); W.Big(title); return true;
    }
    void EndDialog() { W.Gap(8); ImGui.EndPopup(); }

    void Dialogs(Vector2 size)
    {
        if (_pick != null) PickWindow(size); else if (_ask is { } q) { bool open = true; if (Dialog("RAXA", size, 520, 0, ref open)) { W.Para(q.text); W.Gap(8); if (W.Btn(q.a, true)) { _ask = null; q.ga(); } W.Same(); if (q.b != null && W.Btn(q.b)) { _ask = null; q.gb!(); } W.Same(); if (W.Btn(L("Cancel"))) _ask = null; EndDialog(); } if (!open) _ask = null; }
        else if (_new != null) NewWindow(size); else if (_solo != null) SoloWindow(size); else if (_import != null) ImportWindow(size); else if (_oldDisc != null) OldDiscWindow(size); else if (_export != null) ExportWindow(size); else if (_settings) SettingsWindow(size); else if (_help) HelpWindow(size); else if (_logOpen) LogWindow(size); else if (_memOpen && Doc != null) MemoryWindow(size);
    }

    void Toasts(Vector2 size)
    {
        float k = Theme.S, y = (Walking ? 60 : 74) * k; var dl = ImGui.GetForegroundDrawList(); for (int i = _toasts.Count - 1; i >= 0; i--) { var (t, g, at) = _toasts[i]; double age = Now - at, life = g >= Grade.Warning ? 9 : 4.5; if (age > life) { _toasts.RemoveAt(i); continue; } float a = (float)Math.Clamp(Math.Min(age * 8, (life - age) * 3), 0, 1); var s = W.V(t); float mw = 460 * k; ImGui.PushFont(Theme.Body); var ts = Loc.Rtl ? ImGui.CalcTextSize(s) : ImGui.CalcTextSize(s, mw); ImGui.PopFont(); float h = ts.Y + 14 * k, x = (size.X - ts.X) / 2; var p = new Vector2(x - 20 * k, y); var q = new Vector2(x + ts.X + 16 * k, y + h); var c = g switch { Grade.Good => Theme.Green, Grade.Info => Theme.F.Dim, Grade.Warning => Theme.Yellow, _ => Theme.C(0xFF4030) }; dl.AddRectFilled(p, q, Theme.X(0x10140C, .93f * a)); dl.AddRectFilled(p, new(p.X + 5 * k, q.Y), Theme.U(c, a)); W.Brackets(dl, p - new Vector2(3) * k, q + new Vector2(3) * k, Theme.U(Theme.F.Bracket, a), 7, 1.5f); dl.AddText(Theme.Body, Theme.Body.FontSize, new(x, y + 7 * k), Theme.X(0xFFFFFF, a), s, Loc.Rtl ? 0 : mw); y += h + 9 * k; }
    }

    void Busy(Vector2 size)
    {
        var j = _jobs.FirstOrDefault(j => j.Block); if (j == null || Now - j.Start < .25) return; float k = Theme.S, w = 380 * k, st = 24 * k; ImGui.SetNextWindowPos(size / 2, ImGuiCond.Always, new(.5f)); ImGui.SetNextWindowSize(new(w, 0)); ImGui.OpenPopup("###busy"); ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(12, 0) * k); bool r = ImGui.BeginPopupModal("###busy", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings); ImGui.PopStyleVar(); if (!r) return; var dl = ImGui.GetWindowDrawList(); var o = ImGui.GetWindowPos(); Skin.Strip(dl, o, new(o.X + w, o.Y + st), j.Name); ImGui.SetCursorPos(new(12 * k, st + 12 * k)); var p = ImGui.GetCursorScreenPos(); float ww = W.Width, h = 14 * k, t = (float)(Now * .8 % 1), q = ww * .3f, a = p.X + (ww + q) * t - q; dl.AddRectFilled(p, p + new Vector2(ww, h), Theme.U(Theme.Strip)); var x0 = new Vector2(MathF.Max(p.X, a), p.Y); var x1 = new Vector2(MathF.Min(p.X + ww, a + q), p.Y + h); if (x1.X > x0.X) { dl.AddRectFilled(x0, x1, Theme.U(Theme.Accent)); W.Hatch(dl, x0, x1, Theme.X(0, .2f), 8); } ImGui.Dummy(new(ww, h + 6 * k)); if (Now - j.Start > 3 && W.Btn(L("Cancel"))) { j.Stop.Cancel(); j.Block = false; } W.Gap(4); ImGui.EndPopup();
    }

    void LogWindow(Vector2 size) { if (Dialog(L("Messages"), size, 760, 480, ref _logOpen)) { ImGui.BeginChild("##l", new(0, -40 * Theme.S)); for (int i = Log.Count - 1; i >= 0; i--) W.Para(Log[i].t, 0, Log[i].g == Grade.Info ? Theme.Text : GradeColor(Log[i].g)); ImGui.EndChild(); if (W.Btn(L("Copy"))) ImGui.SetClipboardText(string.Join("\n", Log.Select(l => l.t))); W.Same(); if (W.Btn(L("Close"))) _logOpen = false; EndDialog(); } }

    // ---------------------------------------------------------------- choosing files
    sealed class PickState { public string Title = "", Dir = "", Name = ""; public Need Need; public Action<string> Go = _ => { }; public string[]? Ends; public List<(string path, string name, bool dir, long size)> List = []; public string? At, Error; public bool Stage; public string Filter = ""; }
    PickState? _pick;
    public void Pick(string title, Need need, Action<string> go, string name = "", string[]? ends = null, bool stage = false) { var p = new PickState { Title = title, Need = need, Go = go, Name = name, Ends = ends, Stage = stage }; var d = Directory.Exists(Set.LastDir) ? Set.LastDir : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); _pick = p; Enter(p, d); }
    static void Enter(PickState p, string dir)
    {
        try { var l = new List<(string, string, bool, long)>(); foreach (var d in Directory.EnumerateDirectories(dir)) { var n = System.IO.Path.GetFileName(d); if (!n.StartsWith('.') && !n.StartsWith('$')) l.Add((d, n, true, 0)); } foreach (var f in Directory.EnumerateFiles(dir)) { var n = System.IO.Path.GetFileName(f); if (!n.StartsWith('.')) l.Add((f, n, false, new FileInfo(f).Length)); } p.List = l.OrderByDescending(x => x.Item3).ThenBy(x => x.Item2, StringComparer.OrdinalIgnoreCase).ToList(); p.Dir = dir; p.At = null; p.Error = null; p.Filter = ""; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { p.Error = L("This folder cannot be opened."); }
    }
    static List<(string name, string path)> Spots()
    {
        var l = new List<(string, string)>(); void A(string n, Environment.SpecialFolder f) { var p = Environment.GetFolderPath(f); if (p.Length > 0 && Directory.Exists(p) && l.TrueForAll(q => q.Item2 != p)) l.Add((n, p)); } A(L("Home"), Environment.SpecialFolder.UserProfile); A(L("Desktop"), Environment.SpecialFolder.DesktopDirectory); A(L("Documents"), Environment.SpecialFolder.MyDocuments); var dn = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"); if (Directory.Exists(dn)) l.Add((L("Downloads"), dn)); try { foreach (var d in DriveInfo.GetDrives()) if (d.IsReady && (OperatingSystem.IsWindows() || d.RootDirectory.FullName is "/" || d.RootDirectory.FullName.StartsWith("/media") || d.RootDirectory.FullName.StartsWith("/mnt") || d.RootDirectory.FullName.StartsWith("/run/media"))) l.Add((d.Name, d.RootDirectory.FullName)); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } return l;
    }
    List<(string name, string path)>? _spots;

    void PickWindow(Vector2 size)
    {
        var p = _pick!; bool open = true; if (!Dialog(p.Title, size, 900, 580, ref open)) { if (!open) _pick = null; return; } float k = Theme.S; _spots ??= Spots(); if (W.Icon("up", Ico.Up, L("One folder up"), false, ImGui.GetFrameHeight(), true, true)) { var u = Directory.GetParent(p.Dir.TrimEnd('/', '\\') is { Length: > 0 } dd ? dd : p.Dir)?.FullName; if (u != null) Enter(p, u); } W.Same(); ImGui.PushStyleColor(ImGuiCol.Text, Theme.FieldText); ImGui.SetNextItemWidth(W.Width - 200 * k); var dir = p.Dir; if (ImGui.InputText("##dir", ref dir, 1000, ImGuiInputTextFlags.EnterReturnsTrue)) { if (Directory.Exists(dir)) Enter(p, dir); else if (File.Exists(dir) && p.Need is Need.File or Need.Any) { ImGui.PopStyleColor(); Done(p, dir); EndDialog(); return; } } ImGui.PopStyleColor(); W.Same(); W.Search("##flt", ref p.Filter); W.Gap(1);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, default(Vector2)); void Mark(ImDrawListPtr d, Vector2 q, uint c, Ico i) => Icons.Draw(d, i, q - new Vector2(1, 8) * k, 16 * k, c); ImGui.BeginChild("##spots", new(170 * k, -46 * k)); foreach (var (n, path) in _spots) if (W.Line("s" + path, n, p.Dir == path, null, false, null, 0, 25, 0, (d, q, c) => Mark(d, q, c, Ico.Folder))) Enter(p, path); if (Set.Recent.Count > 0) { W.Gap(6); W.Cap(L("Opened lately")); foreach (var r in Set.Recent.Select(r => Directory.Exists(r) ? r : System.IO.Path.GetDirectoryName(r)).OfType<string>().Distinct().Take(8)) if (W.Line("q" + r, System.IO.Path.GetFileName(r.TrimEnd('/', '\\')), false, null, false, null, 0, 25)) Enter(p, System.IO.Path.GetDirectoryName(r.TrimEnd('/', '\\')) ?? r); } ImGui.EndChild(); ImGui.SameLine(0, 8 * k);
        ImGui.BeginChild("##files", new(0, -46 * k)); if (p.Error != null) W.Para(p.Error, 0, Theme.Bad); bool gone = false; foreach (var (path, n, isDir, len) in p.List)
        {
            if (p.Filter.Length > 0 && !n.Contains(p.Filter, StringComparison.OrdinalIgnoreCase)) continue; bool good = isDir || p.Need != Need.Folder && (p.Ends == null || p.Ends.Any(e => n.EndsWith(e, StringComparison.OrdinalIgnoreCase))); if (!good) continue; bool st = isDir && p.Stage && p.List.Count < 400 && StageCache(path); bool hit = W.Line("f" + path, n, p.At == path, isDir ? st ? L("STAGE") : null : len > 1 << 20 ? $"{len / 1048576.0:0.0} MB" : $"{Math.Max(1, len / 1024)} KB", false, null, 0, 25, 0, (d, q, c) => Mark(d, q, c, st ? Ico.Stage : isDir ? Ico.Folder : Ico.File)); W.Seen["file:" + n] = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax()); if (hit) { p.At = path; if (!isDir && p.Need == Need.Save) p.Name = n; } if (ImGui.IsItemHovered() && ImGui.IsMouseDoubleClicked(0)) { if (isDir) { Enter(p, path); break; } if (p.Need is Need.File or Need.Any) { Done(p, path); gone = true; break; } }
        } ImGui.EndChild(); ImGui.PopStyleVar(); if (gone) { EndDialog(); return; } W.Gap(3);
        if (p.Need == Need.Save) { ImGui.AlignTextToFramePadding(); W.Label(L("Name")); W.Same(); ImGui.PushStyleColor(ImGuiCol.Text, Theme.FieldText); ImGui.SetNextItemWidth(W.Width - 300 * k); ImGui.InputText("##name", ref p.Name, 200); ImGui.PopStyleColor(); W.Seen["filename"] = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax()); W.Same(); }
        string? choice = p.Need switch { Need.Save => p.Name.Length > 0 ? System.IO.Path.Combine(p.Dir, p.Name) : null, Need.Folder => p.At != null && Directory.Exists(p.At) ? p.At : p.Dir, _ => p.At != null && File.Exists(p.At) ? p.At : p.Need == Need.Any ? p.At ?? p.Dir : null }; bool fold = choice != null && Directory.Exists(choice) && p.Need != Need.Save; if (W.Btn(p.Need == Need.Save ? L("Save here") : fold ? L("Take the folder {0}", Short(System.IO.Path.GetFileName(choice!.TrimEnd('/', '\\')))) : L("Open"), true, 0, null, choice != null)) { if (p.Need == Need.Save && File.Exists(choice)) { var c = choice!; _pick = null; Ask(L("{0} exists. Replace it?", p.Name), L("Replace"), () => { Set.LastDir = p.Dir; Set.Save(); p.Go(c); }); } else Done(p, choice!); } W.Same(); if (W.Btn(L("Cancel"))) open = false; EndDialog(); if (!open) _pick = null;
    }
    static string Short(string s) => s.Length > 26 ? s[..24] + ".." : s; readonly Dictionary<string, bool> _isStage = []; bool StageCache(string p) { if (_isStage.TryGetValue(p, out var v)) return v; try { v = IsStage(p); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } return _isStage[p] = v; }
    void Done(PickState p, string path) { _pick = null; Set.LastDir = p.Dir; Set.Save(); Try(() => p.Go(path)); }

    public void PickOpen() => Pick(L("Open a stage or project"), Need.Any, OpenAny, "", [".raxa", "_zar", ".dar", ".qar", ".cnf", ".gcx", ".gcx_us", ".gcx_eu", ".gcx_jp"], true);
    public void PickImport() => Pick(L("Import a model or map"), Need.Any, ImportFrom, "", [.. Imported.SceneEndings, .. Imported.GameEndings, .. Imported.DiscEndings, .. PictureFile.Endings]);

    // ---------------------------------------------------------------- new map
    sealed class NewState { public string Name = "my_map"; public string? Base; public int Start, Game = 2, From, Mode, Need; public string Stage = "n01kai"; } NewState? _new;
    public void NewDialog() { var l = Discs(0); _new = new() { Base = Set.OtherStages.FirstOrDefault(Directory.Exists), From = l.Count > 0 ? 0 : Set.OtherStages.Any(Directory.Exists) ? 1 : 0, Game = l.Any(d => d.Game == 2) || l.Count == 0 ? 2 : 1 }; }
    void NewWindow(Vector2 size)
    {
        var n = _new!; bool open = true; if (Dialog(L("New map"), size, 660, 0, ref open))
        {
            float k = Theme.S; W.Text(L("Name"), ref n.Name, 40); if (W.Combo(L("Kind of stage"), ref n.Mode, [L("Multiplayer (versus)"), L("Single player (mission)")])) n.Stage = Usual(n); W.Head(L("Base stage")); W.Para(L("A map needs the script, sounds, letters and program module of a stage of the game. The map of that stage is taken out, the rest stays."), 0, Theme.Muted); W.Combo(L("Take it from"), ref n.From, [L("My game disc"), L("A stage folder"), L("Nowhere yet")]);
            if (n.From == 0)
            {
                var l = Discs(n.Game); int g = n.Game - 1; if (W.Combo(L("Game"), ref g, ["Portable Ops", "Portable Ops Plus"])) { n.Game = g + 1; l = Discs(n.Game); n.Stage = Usual(n); } if (l.Count == 0) { W.Para(L("Show RAXA your own disc of this game: an ISO or CSO file."), 0, Theme.Warm); if (W.Btn(L("Add a disc ..."), true)) { var q = n; _new = null; PickDisc(() => { var a = Set.Discs.Count > 0 ? Look(Set.Discs[^1]) : null; if (a?.Error == null && a != null) q.Game = a.Game; _new = q; }); } }
                else { var st = l.SelectMany(d => d.Stages).Distinct().Where(s => n.Mode == 1 ? SoloStage(s) : s.Length > 2 && s[0] == 'n' && char.IsDigit(s[1])).OrderBy(s => n.Mode == 1 && s.StartsWith("train") ? 0 : 1).ThenBy(s => s).ToList(); if (n.Mode == 1) st = Needed(n, st); int i = Math.Max(0, st.IndexOf(n.Stage)); if (st.Count > 0) { if (W.Combo(L("Stage"), ref i, st)) { } n.Stage = st[i]; } if (n.Mode == 1) W.Info(L("It brings"), Brings(n.Game, n.Stage)); W.Info(L("Regions"), string.Join("  ", l.Select(d => d.Region.ToUpperInvariant()))); if (l.Count < 3) W.Hint(L("The map gets files for these regions. Add your other discs in the settings to have US, EU and JP.")); if (n.Mode == 1) W.Hint(n.Game == 2 ? L("train stages: one order, all soldiers out. trneko stages: the Infinity missions, their rules can be chosen. bossrush stages: a boss.") : L("st01 to st20 are the stages of the story, each with several versions.")); else if (n.Game == 2) W.Hint(L("n01kai is the usual base. For moving water take n06kai.")); }
            }
            else if (n.From == 1) { W.Info(L("Folder"), n.Base ?? L("not chosen"), n.Base == null ? Theme.Warm : null, .2f); W.Gap(2); if (W.Btn(L("Choose a stage folder ..."), n.Base == null)) Choose(); }
            else W.Hint(L("Without a base you can build, light, check and walk, and save for Blender. The base can be added later, before the export."));
            W.Head(L("Begin with")); foreach (var (t, i) in new[] { (L("An empty map"), 0), (L("A floor of 40 x 40 m"), 1), (L("The map of the base stage"), 2) }) { if (i == 2 && n.From == 2) continue; if (W.Line("o" + i, t, n.Start == i, null, false, null, 0, 27, 0, null, true, true)) n.Start = i; W.Seen["start" + i] = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax()); W.Gap(0); } W.Gap(6);
            bool ready = n.From == 2 || n.From == 1 && n.Base != null || n.From == 0 && Discs(n.Game).Count > 0; if (W.Btn(L("Create"), true, 0, null, ready)) { _new = null; Guard(() => Create(n)); } W.Same(); if (W.Btn(L("Cancel"))) open = false; EndDialog();
        }
        if (!open) _new = null; void Choose() => Pick(L("Choose a stage folder"), Need.Any, p => { _new = n; var d = File.Exists(p) && System.IO.Path.GetFileName(p) != "_zar" ? System.IO.Path.GetDirectoryName(p)! : p; if (File.Exists(d) || IsStage(d)) { n.Base = d; Remember(d); } else Say(L("There is no stage in this folder: a script (scenerio.gcx) or a _zar file is missing."), Grade.Warning); }, "", ["_zar", ".dar", ".gcx", ".gcx_us", ".gcx_eu", ".gcx_jp"], true);
    }
    static readonly string[] Needs = ["", "kinds", "dog", "guncamera", "camera", "mine", "barrel", "boss:Python", "boss:Null", "boss:MetalGear", "boss:Cunningham", "boss:Gene"];
    static string NeedTitle(string w) => w switch { "" => L("Soldiers or nothing special"), "kinds" => L("Rules to choose: goal, clock, stealth ..."), "dog" => L("Dogs"), "guncamera" => L("Gun cameras and claymores"), "camera" => L("Cameras that call soldiers"), "mine" => L("Mines"), "barrel" => L("Explosive barrels"), _ => L("Boss: {0}", w[5..].Replace("MetalGear", "Metal Gear")) };
    List<string> Needed(NewState n, List<string> all)
    {
        var can = Needs.Where(w => w == "" || all.Any(s => Bases.Has(n.Game, s, w))).ToList(); int i = Math.Max(0, can.IndexOf(Needs[n.Need])); if (W.Combo(L("It must have"), ref i, can.ConvertAll(NeedTitle))) n.Need = Array.IndexOf(Needs, can[i]); var l = can[i] == "" ? all : all.Where(s => Bases.Has(n.Game, s, can[i])).OrderByDescending(s => Bases.Has(n.Game, s, "ladder")).ThenByDescending(s => Bases.Has(n.Game, s, "rail")).ThenBy(s => s).ToList(); if (!l.Contains(n.Stage)) n.Stage = l[0]; return l;
    }
    static string Brings(int game, string stage) { var w = Bases.Of(game, stage); var o = new List<string>(); foreach (var x in w) o.Add(x switch { "ladder" => L("ladders"), "rail" => L("railings"), "kinds" => L("rules"), "clock" => L("clock"), "goal" => L("goals"), "dog" => L("dogs"), "guncamera" => L("gun cameras"), "claymore" => L("claymores"), "barrel" => L("explosive barrels"), "camera" => L("cameras"), "mine" => L("mines"), "truck" => L("truck"), _ => x.StartsWith("men") ? L("{0} soldier types", x[3..]) : x.StartsWith("boss:") ? L("Boss: {0}", x[5..].Replace("MetalGear", "Metal Gear")) : x }); return o.Count > 0 ? string.Join(", ", o) : "-"; }
    static bool SoloStage(string s) => s.StartsWith("train") && s.Length == 7 && char.IsDigit(s[5]) || s.StartsWith("trneko") || s.StartsWith("bossrush") || s.StartsWith("st") && s.Length > 3 && char.IsDigit(s[2]);
    static string Usual(NewState n) => n.Mode == 1 ? n.Game == 2 ? "train03" : "st01" : n.Game == 2 ? "n01kai" : "n01";
    void Remember(string d) { Set.OtherStages.Remove(d); Set.OtherStages.Insert(0, d); if (Set.OtherStages.Count > 8) Set.OtherStages.RemoveAt(8); Set.Save(); }
    void Create(NewState n) => Run(L("Making the map"), _ => { var notes = new List<string>(); if (n.From == 2) return StageIo.Empty(n.Name); var st = n.From == 0 ? FromDiscs(n.Game, n.Stage) : Stage.Open(n.Base!); if (st.Plain) st.SetRegion(st.GuessRegion()); if (n.Start == 2) { var d = StageIo.Load(st, notes); d.Title = n.Name; return d; } return StageIo.NewFrom(st, n.Name, notes); }, d => { Show(d, n.Start != 2); if (n.Start == 1) { Shape = ShapeSpec.Default(ShapeKind.Floor) with { W = 40000, D = 40000, Tile = 4000 }; PutShape(V3.Zero, V3.Up); d.ClearHistory(); Sel.Clear(); UseTool(Tool.Select); } Shape = ShapeSpec.Default(ShapeKind.Box); Say(L("The map is ready. Start with the Model step."), Grade.Good); if (n.Mode == 1 && d.Mission == null && n.From != 2) Say(L("This base is a versus stage: it brings no player and no soldiers."), Grade.Warning); }, true);

    // ---------------------------------------------------------------- versus map to single player stage
    NewState? _solo;
    public void SoloDialog() { var l = Discs(0); _solo = new() { Mode = 1, Game = l.Any(d => d.Game == 2) || l.Count == 0 ? 2 : 1, From = l.Count > 0 ? 0 : 1 }; _solo.Stage = Usual(_solo); }
    public void SoloBase(string stage) { if (_solo != null) { _solo.Need = Array.FindIndex(Needs, w => w == "guncamera"); _solo.Stage = stage; _soldiers = 2; } }
    void SoloWindow(Vector2 size)
    {
        var n = _solo!; bool open = true; if (Dialog(L("Make a single player stage from it"), size, 640, 0, ref open))
        {
            W.Para(L("Script, soldiers, sounds and program come from a single player stage of your own disc. The map, its light, its collision and its objects come from the open map."), 0, Theme.Muted); W.Combo(L("Take it from"), ref n.From, [L("My game disc"), L("A stage folder")]);
            if (n.From == 0) { var l = Discs(n.Game); int g = n.Game - 1; if (W.Combo(L("Game"), ref g, ["Portable Ops", "Portable Ops Plus"])) { n.Game = g + 1; n.Stage = Usual(n); l = Discs(n.Game); } if (l.Count == 0) { W.Para(L("Show RAXA your own disc of this game: an ISO or CSO file."), 0, Theme.Warm); if (W.Btn(L("Add a disc ..."), true)) { var q = n; _solo = null; PickDisc(() => _solo = q); } } else { var st = l.SelectMany(d => d.Stages).Distinct().Where(SoloStage).OrderBy(s => s.StartsWith("train") ? 0 : 1).ThenBy(s => s).ToList(); if (st.Count > 0) { st = Needed(n, st); int i = Math.Max(0, st.IndexOf(n.Stage)); W.Combo(L("Stage"), ref i, st); n.Stage = st[i]; W.Info(L("It brings"), Brings(n.Game, n.Stage)); } } }
            else { W.Info(L("Folder"), n.Base ?? L("not chosen"), n.Base == null ? Theme.Warm : null, .2f); if (W.Btn(L("Choose a stage folder ..."), n.Base == null)) { var q = n; _solo = null; Pick(L("Choose a stage folder"), Need.Folder, p => { q.Base = p; _solo = q; }, "", null, true); } }
            W.Int(L("Soldiers"), ref _soldiers, 1, MaxSoldiers); W.Gap(6); if (W.Btn(L("Make it"), true, 0, null, n.From == 1 ? n.Base != null : Discs(n.Game).Count > 0)) { _solo = null; var src = Doc!.Freeze(); int c = _soldiers; Guard(() => Run(L("Making the map"), t => { var notes = new List<string>(); var st = n.From == 0 ? FromDiscs(n.Game, n.Stage) : Stage.Open(n.Base!); if (st.Plain) st.SetRegion(st.GuessRegion()); return SoloMake.Convert(src, st, c, notes, t); }, d => { Show(d); Go(Step.Spawns); Say(L("The single player stage is ready: {0} soldiers with routes.", d.All<GuardObj>().Count()), Grade.Good); }, true)); } W.Same(); if (W.Btn(L("Cancel"))) open = false; EndDialog();
        }
        if (!open) _solo = null;
    }

    // ---------------------------------------------------------------- import
    /// <summary>The stages of a disc of the first game: one click brings its map.</summary>
    void OldDiscWindow(Vector2 size)
    {
        var (path, stages, find) = _oldDisc!.Value; bool open = true; if (Dialog(L("Choose a stage"), size, 560, 600, ref open))
        {
            W.Label(System.IO.Path.GetFileName(path), null, Theme.Bold); W.Search("##old", ref find); _oldDisc = (path, stages, find); ImGui.BeginChild("##olds", new(0, -12 * Theme.S)); foreach (var s in stages.Where(s => s.Contains(find, StringComparison.OrdinalIgnoreCase))) if (W.Line("o" + s, s, false, null, false, null, 0, 24, 0, null, true, true)) { _oldDisc = null; ImportFrom(path, s); } ImGui.EndChild(); EndDialog();
        }
        if (!open) _oldDisc = null;
    }

    void ImportWindow(Vector2 size)
    {
        var im = _import!; var o = _importOpt; bool open = true; if (_importRole is { } r0) { o.Role = r0; _importRole = null; } if (Dialog(L("Import"), size, 760, 600, ref open))
        {
            W.Label(System.IO.Path.GetFileName(im.Source.TrimEnd('/', '\\')), null, Theme.Bold); var b = im.Bounds().Size * im.Scale / 1000; if (im.ZUp) b = new(b.X, b.Z, b.Y); W.Label(L("Size on the map: {0} x {1} x {2} m, {3} faces, {4} pictures", b.X.ToString("0.0"), b.Y.ToString("0.0"), b.Z.ToString("0.0"), im.Faces, im.Pictures.Count), Theme.Warm); float k = Theme.S; ImGui.BeginChild("##imp", new(0, -46 * k));
            if (im.Missing.Count > 0) { W.Para(L("Pictures not found ({0}): {1}", im.Missing.Count, string.Join(", ", im.Missing.Take(12)) + (im.Missing.Count > 12 ? " ..." : "")), 0, Theme.Warm); if (W.Btn(L("Where are the pictures? ..."), true)) Pick(L("Choose the folder or ZIP file with the pictures"), Need.Any, p => MorePictures([p]), "", [".zip", .. PictureFile.Endings]); W.Hint(L("Or drop the folder, the ZIP file or the pictures on this window. Faces without a picture stay grey.")); }
            double sc = im.Scale; W.Num(L("Scale"), ref sc, .0001, 100000, .5f, "%.4g"); im.Scale = sc; W.Hint(L("1000 is right for a file in metres. A soldier is 1.8 m tall: compare with the size above.")); W.Check(L("The file has Z upwards"), ref im.ZUp);
            if (im.Models.Count > 0) { int role = (int)o.Role; if (W.Combo(L("Use it as"), ref role, [L("Part of the map"), L("Object placed by the script"), L("Sky"), L("Template, not exported")])) o.Role = (Role)role; W.Check(L("One thing for all of it"), ref o.OneObject, L("Else every model of the file becomes a thing of its own")); if (Doc != null && Doc.All<MeshObj>().Any(m => m.Role == Role.Level)) W.Check(L("Take the old model of the map away"), ref o.ReplaceLevel); W.Check(L("Put its lowest point on the ground"), ref o.OnFloor); if (im.Collision.Count == 0 && o.Role == Role.Level) W.Check(L("Make collision from it"), ref o.MakeCollision); int z = Array.IndexOf(Sizes, o.MaxPicture); if (W.Combo(L("Pictures at most"), ref z, Sizes.Select(s => s + " px").ToList())) o.MaxPicture = Sizes[z]; }
            if (im.Collision.Count > 0) W.Check(L("Its collision: {0} faces", im.Collision.Count), ref o.Collision); if (im.Zones.Count > 0) W.Check(L("Its zones: {0}", im.Zones.Count), ref o.Zones); if (im.Lights != null) W.Check(L("Its lamps: {0}", im.Lights.Lights.Count), ref o.Lights); if (im.Places.Count > 0) W.Check(L("Its spawns: {0}", im.Places.Count), ref o.Places);
            if (im.Models.Count > 1) { W.Head(L("Models in it")); if (W.Btn(L("All"))) im.Models.ForEach(m => m.Take = true); W.Same(); if (W.Btn(L("None"))) im.Models.ForEach(m => m.Take = false); foreach (var m in im.Models.OrderByDescending(m => m.Mesh.Count).Take(400)) { if (W.Line("m" + m.GetHashCode(), m.Name, m.Take, L("{0} faces", m.Mesh.Count), false, null, 0, 24, 0, null, true, true)) m.Take = !m.Take; } } ImGui.EndChild();
            if (im.Faces > 40000 && o.Role == Role.Level) { W.Label(L("{0} faces are too many for a PSP: about 25000 is the most that maps in service have.", im.Faces), Theme.Warm, Theme.Small); }
            if (W.Btn(L("Import"), true, 0, null, im.Faces > 0 || im.Collision.Count > 0 || im.Lights != null || im.Zones.Count > 0)) { _import = null; void Go() { var d = Doc!; bool empty = !d.All<MeshObj>().Any(m => m.Role == Role.Level); List<int> ids = []; Edit(L("Import"), () => ids = im.Put(d, o)); Sel.Set(ids.Count < 40 ? ids : []); if (empty) Cam.Frame(d.Bounds(), 35, 32); Say(L("{0} things came in.", ids.Count), Grade.Good); } if (Doc == null) { Show(StageIo.Empty(System.IO.Path.GetFileNameWithoutExtension(im.Source.TrimEnd('/', '\\')))); Say(L("This map has no base stage yet. Add one in the export window before you make the files of the game."), Grade.Info); } Go(); } W.Same(); if (W.Btn(L("Cancel"))) open = false; EndDialog();
        }
        if (!open) _import = null;
    }

    // ---------------------------------------------------------------- export
    Exporter.Options? _export; string _exportDir = ""; List<string>? _exportNotes;
    public void ExportDialog() { if (Doc == null) return; _export = new() { Name = Exporter.Clean(Doc.Title), Author = Set.Author }; _exportNotes = null; if (_exportDir.Length == 0) _exportDir = System.IO.Path.Combine(Directory.Exists(Set.LastDir) ? Set.LastDir : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "RAXA_export"); }
    void ExportWindow(Vector2 size)
    {
        var o = _export!; var d = Doc!; bool open = true; if (Dialog(L("Export the stage"), size, 760, 620, ref open))
        {
            float k = Theme.S; ImGui.BeginChild("##ex", new(0, -46 * k)); if (_exportNotes != null) { W.Label(L("Finished"), Theme.Good, Theme.Title); W.Label(_exportDir); W.Gap(3); foreach (var n in _exportNotes) W.Para(n); }
            else
            {
                if (d.Base == null) { W.Para(L("This map has no base stage: its script, sounds, letters and program module are needed for the game. Take one from your disc, or choose a stage folder."), 0, Theme.Warm); foreach (var g in new[] { 2, 1 }) if (Discs(g).Count > 0) { var s = g == 2 ? "n01kai" : "n01"; if (W.Btn(L("{0} from your disc", (g == 2 ? "MPO+ " : "MPO ") + s), true)) SetBase(() => FromDiscs(g, s)); W.Same(); } if (W.Btn(L("Choose a stage folder ..."), Discs(0).Count == 0)) PickStage(p => SetBase(() => Stage.Open(p))); }
                else
                {
                    W.Head(L("Regions")); var has = d.Base.Has3; foreach (var r in Stage.Regions) { bool there = has.Contains(r); if (there) { bool on = o.Regions.Contains(r); if (W.Check($"{r.ToUpperInvariant()}   scenerio.gcx_{r}  {d.Base.Module}.rlc_{r}  minifont.fcx_{r}", ref on)) { if (on) o.Regions.Add(r); else o.Regions.Remove(r); } continue; } W.Info(r.ToUpperInvariant(), L("missing"), Theme.Warm, .2f); var z = ImGui.GetItemRectMax(); var q = ImGui.GetCursorPos(); float bw = 190 * k; ImGui.SetCursorScreenPos(new(z.X - bw - 2 * k, ImGui.GetItemRectMin().Y + k)); var dk = Discs(GameOf(d.Base)).Find(x => x.Region == r && x.Stages.Contains(d.Base.Module!)); if (dk != null) { if (W.Btn(L("Add from your disc") + "##" + r, true, bw, null, true, false, 24)) AddRegion(() => { using var x = new Disc(dk.Path); return x.Open(d.Base.Module!)!; }, r); } else if (W.Btn(L("Add from a folder ...") + "##" + r, false, bw, null, true, false, 24)) PickStage(p => { AddRegion(() => Stage.Open(p), r); _export = o; }); ImGui.SetCursorPos(q); }
                    W.Hint(L("Script, letters and program module differ from region to region, everything else is the same. RAXA puts every change into all of them."));
                }
                W.Head(L("Folders")); W.Text(L("Name of the stage"), ref o.Name, 40); W.Text(L("Write into"), ref _exportDir, 600); W.Gap(1); if (W.Btn(L("Choose a folder ..."))) { var e = o; Pick(L("Choose a folder"), Need.Folder, p => { _exportDir = p; _export = e; }); }
                W.Check(L("One folder for each region: US, EU, JP"), ref o.Apart); W.Check(L("All regions together in files/stage, with checksums (for SaveMGO)"), ref o.Together); W.Check(L("As on the disc too: names without a region, and a packed _zar"), ref o.Disc);
                if (d.Base != null) { W.Head(L("Package to hand over")); W.Check(L("One ZIP with the stage, the project, the check and pictures"), ref o.Package); if (o.Package) { if (W.Text(L("Made by"), ref o.Author, 60)) Set.Author = o.Author; W.Text(L("About the map"), ref o.About, 300); W.Hint(L("Give this file to SaveMGO when you want them to look at your map.")); } }
                W.Head(L("The other game or another module too")); W.Hint(L("The same map on the files of another stage, for example MPO beside MPO+. Choose the stage folder of each region.")); foreach (var (lab, st) in o.Others.ToList()) { W.Label($"{lab}: {st.Module}  {string.Join(" ", st.Has3).ToUpperInvariant()}"); W.Same(); if (W.Btn(L("Take away") + "##" + lab)) o.Others.RemoveAll(x => x.label == lab); } if (W.Btn(L("Add a stage ..."))) PickStage(p => { var s = Stage.Open(p); var g = s.GuessRegion(); if (s.Plain) s.SetRegion(g); var same = o.Others.FindIndex(x => x.stage.Module == s.Module); if (same >= 0) { foreach (var r in s.Has3) o.Others[same].stage.AddRegion(s.Plain ? s : One(s, r), r); } else o.Others.Add((s.Module?.EndsWith("kai") == true ? "MPO+ " + s.Module : "MPO " + s.Module, s)); _export = o; });
            } ImGui.EndChild();
            if (_exportNotes == null) { if (W.Btn(L("Export now"), true, 0, null, o.Apart || o.Together || o.Disc)) DoExport(o); W.Same(); if (W.Btn(L("Cancel"))) open = false; } else { if (W.Btn(L("Show the folder"), true)) OpenFolder(_exportDir); W.Same(); if (W.Btn(L("Try it in PPSSPP ..."), false, 0, L("Puts the map into a copy of your disc and starts the emulator"))) TryGame(); W.Same(); if (W.Btn(L("Close"))) open = false; } EndDialog();
        }
        if (!open) _export = null; void PickStage(Action<string> go) { var e = o; Pick(L("Choose a stage folder"), Need.Any, p => { _export = e; var q = File.Exists(p) && System.IO.Path.GetFileName(p) != "_zar" ? System.IO.Path.GetDirectoryName(p)! : p; if (File.Exists(q) || IsStage(q)) go(q); else Say(L("There is no stage in this folder: a script (scenerio.gcx) or a _zar file is missing."), Grade.Warning); }, "", ["_zar", ".dar", ".gcx", ".gcx_us", ".gcx_eu", ".gcx_jp"], true); }
    }
    static Stage One(Stage s, string r) => Stage.From(s.Name, s.ForRegion(r, true).Select(f => (f.Key, f.Value)));
    void AddRegion(Func<Stage> from, string r) => Try(() => { var s = from(); Edit(L("Regions"), () => { var b = Doc!.Base!.Copy(); b.AddRegion(s, r); Doc.Base = b; }); Say(L("{0} is there now.", r.ToUpperInvariant()), Grade.Good); });
    public void SetBase(string p) => SetBase(() => Stage.Open(p));
    void SetBase(Func<Stage> from) => Try(() => { var s = from(); if (s.Plain) s.SetRegion(s.GuessRegion()); Edit(L("Base stage"), () => { Doc!.Base = s; Doc.Dirty = (Part)0xFF; foreach (var m in Doc.All<MeshObj>().Where(m => m.Role is Role.Prop or Role.Sky).ToList()) Doc.Own<MeshObj>(m.Id)!.Record = m.Record == -2 ? -2 : -1; }); if (s.Folder is { } f) Remember(f); Say(L("{0} is the base now.", s.Name), Grade.Good); });
    void DoExport(Exporter.Options o) { if (o.Package) o.Pictures = MapViews(); Set.Save(); var d = Doc!.Freeze(); var dir = _exportDir; Run(L("Writing the files"), _ => { Directory.CreateDirectory(dir); var notes = new List<string>(); var made = Exporter.Run(d, dir, o, notes); notes.Add(L("{0} files written.", made.Count)); return notes; }, n => { _exportNotes = n; _export = o; Say(L("The stage is exported."), Grade.Good); }, true); }
    /// <summary>The map from above and from four sides, as PNG.</summary>
    Dictionary<string, byte[]> MapViews()
    {
        var o = new Dictionary<string, byte[]>(); var b = Core.Box.Empty; foreach (var m in Doc!.All<MeshObj>().Where(m => !m.Hidden && m.Role is not (Role.Sky or Role.Guide))) b.Add(m.Bounds()); if (b.IsEmpty) return o; using var t = new Render.Target(4); t.Size(1280, 720); var v = new Render.ViewSet { Grid = false, Labels = false, Fog = false, Guides = false }; float far = (float)Math.Max(b.Size.X, b.Size.Z);
        foreach (var (n, yaw, pitch, dist) in new[] { ("above", 0f, 89f, 1.05f), ("side_1", 35f, 32f, 1.1f), ("side_2", 125f, 32f, 1.1f), ("side_3", 215f, 32f, 1.1f), ("side_4", 305f, 32f, 1.1f) })
        {
            var cam = new Render.Camera { Focus = b.Center.F, Dist = Math.Max(far * dist, 4000), Yaw = yaw, Pitch = pitch, W = t.W, H = t.H }; t.Begin(); Scene.Draw(Doc, cam, v, new(), new(.15f)); t.End(); o[n] = PictureFile.Png(t.Read());
        }
        return o;
    }
    public void ExportTo(string dir) { ExportDialog(); _exportDir = dir; DoExport(_export!); }
    void OpenFolder(string p) { try { if (OperatingSystem.IsWindows()) Process.Start("explorer.exe", $"\"{p}\""); else Process.Start(new ProcessStartInfo("xdg-open", $"\"{p}\"") { UseShellExecute = false, RedirectStandardError = true }); } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { Say(p, Grade.Info); } }


    // ---------------------------------------------------------------- the user's discs and the real game
    sealed record DiscInfo(string Path, string Id, int Game, string Region, List<string> Stages, string? Error); readonly Dictionary<string, DiscInfo> _discs = [];
    /// <summary>What a disc holds, read once.</summary>
    DiscInfo Look(string p) { lock (_discs) return LookOnce(p); }
    DiscInfo LookOnce(string p) { if (_discs.TryGetValue(p, out var i)) return i; try { using var d = new Disc(p); i = new(p, d.Id, d.Game, d.Region, d.Stages(), null); } catch (Exception e) when (Known(e)) { i = new(p, "", 0, "", [], Tr.Why(e)); } return _discs[p] = i; }
    List<DiscInfo> Discs(int game) => Set.Discs.Select(Look).Where(d => d.Error == null && (game == 0 || d.Game == game)).ToList();
    void AddDisc(string p) { var d = Look(p); if (d.Error != null) { _discs.Remove(p); Say(d.Error, Grade.Warning); return; } Set.Discs.RemoveAll(q => q == p || Look(q).Id == d.Id); Set.Discs.Add(p); Set.Save(); Say(L("{0} {1} is known now.", d.Game == 2 ? "MPO+" : "MPO", d.Region.ToUpperInvariant()), Grade.Good); }
    void PickDisc(Action? then = null) => Pick(L("Your game disc (ISO or CSO)"), Need.Any, p => { AddDisc(p); then?.Invoke(); }, "", [".iso", ".cso"]);
    /// <summary>The stage of a disc with the files of every region whose disc is known.</summary>
    Stage FromDiscs(int game, string stage) { var l = Discs(game).Select(d => new Disc(d.Path)).ToList(); try { return Disc.Open(l, stage) ?? throw new MapError("the disc has no stage {0}: the base stage belongs to the other game", stage); } finally { l.ForEach(d => d.Dispose()); } }

    public void OpenSettings() => _settings = true;
    public void TryGame()
    {
        var d = Doc; if (d?.Base == null) { Say(L("This map has no base stage yet."), Grade.Warning); return; } int game = GameOf(d.Base); var disc = Discs(game).OrderBy(x => x.Region switch { "us" => 0, "eu" => 1, _ => 2 }).FirstOrDefault(x => d.Base.Has3.Count == 0 || d.Base.Has3.Contains(x.Region)); var e = _export; if (disc == null) { _export = null; Ask(L("For the test RAXA needs your own disc of the game as an ISO or CSO file. It makes a copy and puts the map in; your file stays as it is."), L("Choose the disc ..."), () => PickDisc(() => { _export = e; if (Discs(game).Count > 0) TryGame(); })); return; }
        if (string.IsNullOrEmpty(Set.Ppsspp) || !File.Exists(Set.Ppsspp)) { _export = null; Pick(L("Where is PPSSPP?"), Need.File, p => { Set.Ppsspp = p; Set.Save(); _export = e; TryGame(); }); return; }
        var f = d.Freeze(); var emu = Set.Ppsspp!; Run(L("Putting the map into the game"), t => { using var x = new Disc(disc.Path); return GameTest.Install(f, x, null, t); }, r => { Say(f.Mission != null ? L("The game starts straight in your stage.") : L("In the game: FREE VS in the title menu, then Create game. The match is on your map."), Grade.Good); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(emu) { UseShellExecute = false, WorkingDirectory = System.IO.Path.GetDirectoryName(emu)!, ArgumentList = { r.iso } }); }, true);
    }

    // ---------------------------------------------------------------- settings and help
    void SettingsWindow(Vector2 size)
    {
        if (!Dialog(L("Settings"), size, 700, 0, ref _settings)) { if (!_settings) Set.Save(); return; } float k = Theme.S; W.Head(L("Language")); float w = (W.Width - 5 * 4 * k) / 6; int m = 0; foreach (var (c, ln) in Loc.All) { if (m++ % 6 > 0) ImGui.SameLine(0, 4 * k); LangKey(c, ln, w); }
        W.Head(L("Window")); int s = Set.Scale <= 0 ? 0 : (int)Math.Round(Set.Scale * 4) - 3; if (W.Combo(L("Size of the texts"), ref s, [L("Automatic"), "100 %", "125 %", "150 %", "175 %", "200 %"])) Set.Scale = s == 0 ? 0 : (s + 3) / 4f; int n = Set.Night ? 1 : 0; if (W.Combo(L("Panels"), ref n, [L("Light"), L("Dark")])) Later(() => SetNight(n == 1)); int b = BlenderKeys ? 1 : 0; if (W.Combo(L("Mouse and keys as in"), ref b, ["Unity", "Blender"])) Set.Keys = b == 1 ? "blender" : "unity"; double sp = Set.Speed; if (W.Slide(L("Flying speed"), ref sp, .2, 4)) Set.Speed = (float)sp; int au = Set.AutoSave; if (W.Int(L("Safety copy every ... minutes"), ref au, 0, 60)) Set.AutoSave = au; var g = Set.Guide; if (W.Check(L("Show the explanations of the steps"), ref g)) Set.Guide = g;
        W.Head(L("Your game discs")); W.Hint(L("ISO or CSO files of your own discs. RAXA takes base stages from them and makes the copy for the test in the game. With the US, EU and JP disc every new map has all three regions at once.")); ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, default(Vector2)); foreach (var p in Set.Discs.ToList()) { var d = Look(p); if (W.Line("d" + p, d.Error ?? $"{(d.Game == 2 ? "Portable Ops Plus" : "Portable Ops")}  {d.Region.ToUpperInvariant()}  {d.Id}   {System.IO.Path.GetFileName(p)}", false, L("Forget"), false, null, 0, 26)) { Set.Discs.Remove(p); _discs.Remove(p); Set.Save(); } } ImGui.PopStyleVar(); W.Gap(2); if (W.Btn(L("Add a disc ..."), true)) { _settings = false; PickDisc(() => _settings = true); }
        W.Head(L("Other programs")); void Prog(string t, string? v, Action<string?> set) { W.Row(t, .2f); W.RowEnd(); var a = ImGui.GetItemRectMin(); var z = ImGui.GetItemRectMax(); W.Fit(ImGui.GetWindowDrawList(), Theme.Body, new(a.X + (z.X - a.X) * .2f + 10 * k, a.Y), (z.X - a.X) * .8f - 130 * k, 26 * k, 0xFFFFFFFF, v ?? W.V(L("not chosen")), 0, false); var q = ImGui.GetCursorPos(); ImGui.SetCursorScreenPos(new(z.X - 108 * k, a.Y + k)); if (W.Btn(L("Choose ...") + "##" + t, false, 105 * k, null, true, false, 24)) { _settings = false; Pick(t, Need.File, p => { set(p); Set.Save(); _settings = true; }); } ImGui.SetCursorPos(q); } Prog("Blender", Set.Blender ?? Imported.FindBlender(), v => Set.Blender = v); Prog("PPSSPP", Set.Ppsspp, v => Set.Ppsspp = v); W.Gap(10); if (W.Btn(L("Close"), true)) { _settings = false; Set.Save(); } EndDialog();
    }
    int _helpAt;
    void HelpWindow(Vector2 size)
    {
        if (!Dialog(L("Help"), size, 960, 640, ref _help)) return; float k = Theme.S; var tabs = new List<string> { L("First steps"), L("Mouse and view"), L("Keys") }; for (int i = 0; i < 9; i++) tabs.Add($"{i + 1}. {StepTitle((Step)i)}"); tabs.Add(L("About RAXA")); ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, default(Vector2)); ImGui.BeginChild("##ht", new(230 * k, -44 * k)); for (int i = 0; i < tabs.Count; i++) if (W.Line("h" + i, tabs[i], _helpAt == i, null, false, null, 0, 28, 0, null, true, true)) _helpAt = i; ImGui.EndChild(); ImGui.PopStyleVar(); ImGui.SameLine(0, 12 * k); ImGui.BeginChild("##hc", new(0, -44 * k)); W.Head(tabs[_helpAt]); W.Gap(4);
        void Lines(params string[] l) { foreach (var t in l) { W.Para(t); W.Gap(3); } } void Keys(params (string a, string b)[] l) { foreach (var (a, b) in l) W.Info(b, a, null, .62f); }
        switch (_helpAt)
        {
            case 0: Lines(L("1. New map: show RAXA your own game disc, or choose the folder of one of your stages as the base."), L("2. Model: import your Blender file, or build with blocks."), L("3. Collision: press the button 'Make collision for everything'."), L("4. Movement: press 'Find railings and ledges', then 'Add them'."), L("5. Spawns: press 'Suggest a layout', then move single ones."), L("6. Light and sky: choose a mood, add lamps."), L("7. Finish: draw the mini map, check, walk, export."), L("The nine steps are at the top. You can go back at any time, and Ctrl+Z takes back whatever you did.")); break;
            case 1: Lines(MouseText(), L("Click chooses, Shift adds. The arrows move, the rings turn, the squares scale."), L("The ball at the top right shows the axes: click one to look along it."), L("Double click on a thing in the list flies to it. A right click opens a menu."), L("Pictures and objects below the view can be pulled into it."), L("In the settings you can choose the mouse and keys of Unity or Blender.")); break;
            case 2: Keys(("Q", L("Choose")), (BlenderKeys ? "G" : "W", L("Move")), (BlenderKeys ? "R" : "E", L("Turn")), (BlenderKeys ? "S" : "R", L("Scale")), ("Tab", L("Single faces")), ("F", L("Show the choice, or everything")), ("H / Alt+H", L("Hide or show") + " / " + L("Show everything")), (BlenderKeys ? "X" : "Del", L("Delete")), (BlenderKeys ? "Shift+D" : "Ctrl+D", L("Duplicate")), ("Ctrl+Z / Ctrl+Y", L("Undo") + " / " + L("Redo")), ("Ctrl+S", L("Save")), ("Ctrl+E", L("Export the stage ...")), ("Num 7 / 1 / 3", L("From above") + " / " + L("From the front") + " / " + L("From the right")), ("Num 5", L("With perspective")), ("Z", L("Edges of the faces")), (BlenderKeys ? "Ctrl+1 ... 9" : "1 ... 9", L("The nine steps")), ("F5", L("Walk on the map")), ("F6", L("Check the map")), ("F1", L("Help"))); break;
            case 12: { float lw = 150 * k; ImGui.Image(_logo, new(lw, lw * _logoH / _logoW)); W.Label("RAXA " + typeof(App).Assembly.GetName().Version!.ToString(3), null, Theme.Page); Lines(L("Map editor and creator for Metal Gear Solid: Portable Ops and Portable Ops Plus."), "RedCode Interactive, SaveMGO", L("Free software under the GNU General Public License, version 2 or later. The source code is on GitHub."), L("The idea of an editor for these stages goes back to Haven by TriggerHappy. RAXA has its own code."), L("RAXA is a work of fans and has no connection with Konami. It contains no file of a game: use your own discs.")); break; }
            default: Lines(StepHelp((Step)(_helpAt - 3)), StepMore(_helpAt - 3)); break;
        }
        ImGui.EndChild(); if (W.Btn(L("Close"), true)) _help = false; EndDialog();
    }
    static string StepMore(int i) => i switch
    {
        0 => L("A PSP draws about 25000 faces for a whole map. Large faces need corners in between, because lamps light the corners. Names in Blender: col_ makes collision, zone_crawl makes a zone, place_ moves a spawn."), 1 => L("Pictures with holes (fences, leaves) use the clear parts of a PNG. The PSP repeats a picture at most 16 times over one face; RAXA cuts longer faces itself."),
        2 => L("Green is floor, blue is wall, yellow is a fence that bullets pass. A face stops only what comes from its front. Under 2500 faces the game is fastest."), 3 => L("A railing needs a floor in front, 1 m of bar and 3.5 m of free fall behind it. RAXA writes the line, the box and the command in all three scripts."), 4 => L("Fewer zones are better. A crawl zone lies over the whole floor that players crawl on, about 0.5 m high."), 5 => L("Every rule has its own list. First spawns of the two teams should not see each other. The check in the last step tells which ones hang in the air or are cut off."),
        6 => L("The game mixes sun, light from everywhere and lamps at every corner of the model while it loads. Too many lamps in one spot can crash it: the check watches that."), 7 => L("Objects can turn by themselves. A sky dome is an object too: it follows the player and can spin. The whole script can be read and changed as text, one file for each region."), _ => L("The export writes cache.dar, cache.qar, the collision, the three scripts, letters, program modules and data.cnf: everything a stage folder needs."),
    };
}
