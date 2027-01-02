// SPDX-License-Identifier: GPL-2.0-or-later
using System.Collections.Concurrent;
using System.Numerics;
using System.Text.Json;
using ImGuiNET;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Common.Input;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using Raxa.Core;
using Raxa.Core.Exchange;
using Raxa.Core.Scene;
using Raxa.Render;
using Raxa.Ui;
using Box = Raxa.Core.Box;
using Vector2 = System.Numerics.Vector2;
using Vector3 = System.Numerics.Vector3;
using static Raxa.Core.Tr;

namespace Raxa;

enum Step { Model, Pictures, Collision, Moves, Zones, Spawns, Light, Effects, Finish }

sealed class Settings
{
    public string Lang { get; set; } = ""; public string Author { get; set; } = ""; public float Scale { get; set; } = 0; public List<string> Recent { get; set; } = []; public string? Blender { get; set; } public string LastDir { get; set; } = ""; public bool Vsync { get; set; } = true; public float Speed { get; set; } = 1; public bool Guide { get; set; } = true; public int AutoSave { get; set; } = 3; public List<string> OtherStages { get; set; } = []; public string? Ppsspp { get; set; } public List<string> Discs { get; set; } = []; public string Keys { get; set; } = "unity"; public bool Night { get; set; }
    static string Dir => Environment.GetEnvironmentVariable("RAXA_HOME") ?? System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "RAXA"); public static string At(string n) { Directory.CreateDirectory(Dir); return System.IO.Path.Combine(Dir, n); }
    public static Settings Load() { try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(At("settings.json"))) ?? new(); } catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); } }
    public void Save() { try { File.WriteAllText(At("settings.json"), JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true })); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    public void Used(string p) { Recent.Remove(p); Recent.Insert(0, p); if (Recent.Count > 12) Recent.RemoveRange(12, Recent.Count - 12); Save(); }
}

/// <summary>Work in the background with a line in the status bar.</summary>
sealed class Job { public string Name = ""; public CancellationTokenSource Stop = new(); public Task Task = Task.CompletedTask; public bool Block; public double Start; }

sealed partial class App
{
    public readonly Settings Set; public MapDoc? Doc; public readonly Selection Sel = new(); public readonly Camera Cam = new(); public readonly Scene3D Scene = new(); public Step Step; public readonly ViewSet[] Views = new ViewSet[9]; public ViewSet View => Views[(int)Step];
    readonly NativeWindow _w; readonly ImGuiLayer _gui; readonly Target _target = new(4); readonly ConcurrentQueue<Action> _later = new(); readonly List<Job> _jobs = []; readonly List<(string t, Grade g, double at)> _toasts = []; public readonly List<(string t, Grade g)> Log = []; int _logo, _logoW, _logoH, _rci, _rciW, _rciH, _smgo, _smgoW, _smgoH; public double Now; double _lastSave; public UiTest? Test; int _savedAuto = -1; string? _crash;

    public static NativeWindow Window(bool hidden, int w, int h)
    {
        var s = new NativeWindowSettings { ClientSize = new(w, h), Title = "RAXA", APIVersion = new(3, 3), Profile = ContextProfile.Core, Flags = ContextFlags.ForwardCompatible, StartVisible = !hidden, StartFocused = true, Vsync = VSyncMode.On, NumberOfSamples = 0, MinimumClientSize = new(1000, 640) };
        try { var p = PictureFile.Read(Loc.Asset("raxa.png")).Resized(64, 64); s.Icon = new WindowIcon(new OpenTK.Windowing.Common.Input.Image(64, 64, p.Rgba)); } catch (FileNotFoundException) { } return new NativeWindow(s);
    }

    public App(NativeWindow w)
    {
        _w = w; Set = Settings.Load(); Arsenal.Source = Donor; Loc.Set(Set.Lang.Length > 0 ? Set.Lang : Loc.System()); _gui = new ImGuiLayer(w); Theme.Night = Set.Night; Theme.Game = 2; Theme.Style(); for (int i = 0; i < 9; i++) Views[i] = new(); Views[2].Collision = true; Views[2].Shade = Shade.Plain; Views[3].Moves = Views[3].Corners = true; Views[3].Shade = Shade.Bright; Views[4].Zones = true; Views[4].Shade = Shade.Bright; Views[5].Places = true; Views[5].Shade = Shade.Bright; Views[6].Lights = true; Views[1].Shade = Shade.Bright; Views[8].Places = false; Views[8].Grid = false; Views[7].Grid = false;
        var l = Trim(PictureFile.Read(Loc.Asset("raxa.png"))); _logo = Tex.Make(l, true, false); (_logoW, _logoH) = (l.W, l.H); var r = PictureFile.Read(Loc.Asset("redcode.png")); _rci = Tex.Make(r, true, false); (_rciW, _rciH) = (r.W, r.H); var q = PictureFile.Read(Loc.Asset("savemgo.png")); _smgo = Tex.Make(q, true, false); (_smgoW, _smgoH) = (q.W, q.H);
        w.FileDrop += e => { var l = e.FileNames.Take(500).ToList(); Later(() => Dropped(l)); }; w.Closing += e => { if (Doc is { Unsaved: true } && !_quit) { e.Cancel = true; AskQuit(); } }; _crash = File.Exists(Settings.At("autosave.raxa")) ? Settings.At("autosave.raxa") : null;
    }
    void AskQuit() => Ask(L("There are changes that are not saved."), L("Save and quit"), () => SaveProject(false, () => { _quit = true; _w.Close(); }), L("Quit without saving"), () => { _quit = true; _w.Close(); });
    bool _quit; public static string L(string s, params object[] a) => T(s, a);
    public void Later(Action a) => _later.Enqueue(a);
    public void Say(string t, Grade g = Grade.Info) { Log.Add((t, g)); if (Log.Count > 500) Log.RemoveAt(0); _toasts.Add((t, g, Now)); if (_toasts.Count > 5) _toasts.RemoveAt(0); }
    public void Fail(Exception e) { Say(Why(e), Grade.Error); try { File.AppendAllText(Settings.At("log.txt"), $"{DateTime.Now:s} {e}\n\n"); } catch (IOException) { } }
    static bool Known(Exception e) => e is FormatException or IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException or IndexOutOfRangeException or InvalidDataException or OverflowException or JsonException or KeyNotFoundException or NotSupportedException or System.ComponentModel.Win32Exception;
    public void Try(Action a) { try { a(); } catch (Exception e) when (Known(e)) { Fail(e); } }

    /// <summary>Runs work beside the window; done gets the result in the main loop.</summary>
    public Job Run<TR>(string name, Func<CancellationToken, TR> work, Action<TR> done, bool block = false)
    {
        var j = new Job { Name = name, Block = block, Start = Now }; var t = j.Stop.Token; j.Task = Task.Run(() => { try { var r = work(t); Later(() => { _jobs.Remove(j); if (!t.IsCancellationRequested) Try(() => done(r)); }); } catch (OperationCanceledException) { Later(() => _jobs.Remove(j)); } catch (Exception e) when (Known(e)) { Later(() => { _jobs.Remove(j); Fail(e); }); } }); _jobs.Add(j); return j;
    }
    public bool Working => _jobs.Count > 0;

    public void Loop()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew(); double last = 0; int idle = 0;
        while (!_w.IsExiting && !GLFWClose())
        {
            NativeWindow.ProcessWindowEvents(false); Now = sw.Elapsed.TotalSeconds; float dt = (float)(Now - last); last = Now; if (Test != null) { dt = Test.Dt; Test.Before(this, _gui); } while (_later.TryDequeue(out var a)) Try(a);
            var sc = Set.Scale > 0 ? Set.Scale : Math.Clamp(_w.TryGetCurrentMonitorScale(out float mx, out _) ? mx : 1, 1, 3); if (OperatingSystem.IsMacOS()) sc = 1; if (Theme.Fonts(Loc.Code, sc)) { _gui.MakeFont(); Theme.Style(); ImGui.GetStyle().ScaleAllSizes(sc); }
            if (_w.FramebufferSize.X > 0) { Frame(dt); if (Test == null || !Test.After(this, _w)) _w.Context.SwapBuffers(); else break; } else Thread.Sleep(50); if (!_w.IsFocused && Test == null && _jobs.Count == 0) { if (++idle > 10) Thread.Sleep(40); } else idle = 0; Title(); Auto();
        }
        foreach (var j in _jobs) j.Stop.Cancel(); if (_quit || Doc is not { Unsaved: true }) try { File.Delete(Settings.At("autosave.raxa")); } catch (IOException) { }
    }
    unsafe bool GLFWClose() => GLFW.WindowShouldClose(_w.WindowPtr) && (_quit || Doc is not { Unsaved: true });
    string _title = ""; void Title() { var t = Doc == null ? "RAXA" : $"{Doc.Title}{(Doc.Unsaved ? " *" : "")} - RAXA"; if (t != _title) _w.Title = _title = t; }
    void Auto() { if (Doc == null || Set.AutoSave <= 0 || Test != null || Doc.Rev == _savedAuto || !Doc.Unsaved || Now - _lastSave < Set.AutoSave * 60 || Working) return; _lastSave = Now; _savedAuto = Doc.Rev; var d = Doc.Freeze(); Run(L("Safety copy"), _ => { ProjectFile.Save(d, Settings.At("autosave.raxa")); return 0; }, _ => { }); }

    void Frame(float dt)
    {
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0); GL.ClearColor(0, 0, 0, 1); GL.Clear(ClearBufferMask.ColorBufferBit); _gui.Begin(dt); W.Seen.Clear(); W.Frame(); W.InDialog = false; var io = ImGui.GetIO(); var size = io.DisplaySize; Keys(); if (Doc == null) Welcome(size); else Work(size, dt); Dialogs(size); Toasts(size); Busy(size); _gui.End();
    }

    void Keys()
    {
        var io = ImGui.GetIO(); if (io.WantTextInput || Walking || AnyDialog) return; bool K(ImGuiKey k) => ImGui.IsKeyPressed(k, false); bool bl = BlenderKeys;
        if (io.KeyCtrl) { if (K(ImGuiKey.O)) PickOpen(); if (K(ImGuiKey.N)) NewDialog(); if (K(ImGuiKey.I)) PickImport(); if (Doc == null) return; if (K(ImGuiKey.Z)) { if (io.KeyShift) Redo(); else Undo(); } if (K(ImGuiKey.Y)) Redo(); if (K(ImGuiKey.S)) SaveProject(io.KeyShift); if (K(ImGuiKey.D)) Duplicate(); if (K(ImGuiKey.A)) SelectAll(); if (K(ImGuiKey.E)) ExportDialog(); for (int i = 0; i < 9; i++) if (K(ImGuiKey._1 + i)) Go((Step)i); return; }
        if (K(ImGuiKey.F1)) _help = true; if (Doc == null || io.MouseDown[1]) return; if (K(ImGuiKey.Q)) UseTool(Tool.Select); if (K(ImGuiKey.F) || K(ImGuiKey.KeypadDecimal) || K(ImGuiKey.Home)) FrameSel(); if (K(ImGuiKey.Delete)) DeleteSel(); if (K(ImGuiKey.H)) { if (io.KeyAlt) ShowAll(); else HideSel(); } if (K(ImGuiKey.Tab)) ToggleFaces(); if (K(ImGuiKey.Escape)) Escape(); if (K(ImGuiKey.F5)) StartWalk(); if (K(ImGuiKey.F6)) { Go(Step.Finish); CheckMap(); } if (K(ImGuiKey.Z)) View.Wire = !View.Wire;
        if (K(ImGuiKey.Keypad7)) LookFrom(Cam.Yaw, 89.9f); if (K(ImGuiKey.Keypad1)) LookFrom(0, 0); if (K(ImGuiKey.Keypad3)) LookFrom(90, 0); if (K(ImGuiKey.Keypad5)) Cam.Flat = !Cam.Flat;
        if (bl) { if (K(ImGuiKey.G)) UseTool(Tool.Move); if (K(ImGuiKey.R)) UseTool(Tool.Turn); if (K(ImGuiKey.S)) UseTool(Tool.Scale); if (K(ImGuiKey.X)) DeleteSel(); if (K(ImGuiKey.A)) SelectAll(); if (K(ImGuiKey.D) && io.KeyShift) Duplicate(); }
        else { if (K(ImGuiKey.W)) UseTool(Tool.Move); if (K(ImGuiKey.E)) UseTool(Tool.Turn); if (K(ImGuiKey.R)) UseTool(Tool.Scale); for (int i = 0; i < 9; i++) if (K(ImGuiKey._1 + i)) Go((Step)i); }
    }
    public void Undo() { if (Doc!.Undo()) { Clean(); } }
    public void Redo() { if (Doc!.Redo()) Clean(); }
    void Clean() { Sel.Ids.RemoveAll(i => Doc!.Find(i) == null); Sel.Faces.Clear(); Sel.Rev++; _picks.Clear(); foreach (var c in Doc!.All<ColObj>()) Scene.Forget(c.Id); }
    public void Go(Step s) { var was = Step; Step = s; if (was != s) { if (Sel.InFaces && !(was is Step.Model or Step.Pictures && s is Step.Model or Step.Pictures)) Sel.InFaces = false; if (Doc != null && Chosen.Any(i => !Fits(i, s))) Sel.Set(Chosen.Where(i => Fits(i, s)).Select(i => i.Id).ToList()); } UseTool(_tool is Tool.Select or Tool.Move or Tool.Turn or Tool.Scale ? _tool : Tool.Select); }

    // ---------------------------------------------------------------- files
    /// <summary>The part of the map that is played on, without the scenery far away.</summary>
    static Box Middle(MapDoc d) { var b = Box.Empty; int n = 0; foreach (var p in d.All<PlaceObj>()) if (!p.Hidden) { b.Add(p.P.Pos); n++; } var all = d.Bounds(); if (n < 8 || b.Size.X + b.Size.Z < 8000) return all; b.Lo -= new V3(7000, 2000, 7000); b.Hi += new V3(7000, 5000, 7000); return b; }
    public void Show(MapDoc d, bool fresh = false) { Doc = d; Sel.Clear(); Sel.InFaces = false; _picks.Clear(); _report = null; _finds = null; _sections.Clear(); _scriptErr = null; Solo = d.Mission != null; if (Solo) { _lowTab = 3; _low3 = true; _lowH = Math.Max(_lowH, 182); } _miniPics = null; _mini = null; _plan = null; Step = Step.Model; Cam.W = 1000; Cam.H = 700; Cam.Frame(fresh && d.All<MeshObj>().All(m => m.Role != Role.Level) ? new Box(new(-6000, 0, -6000), new(6000, 2000, 6000)) : Middle(d), 35, 32); Cam.Jump(); _tool = Tool.Select; }

    public void Guard(Action go) { if (Doc is { Unsaved: true }) Ask(L("There are changes that are not saved."), L("Save"), () => SaveProject(false, go), L("Go on without saving"), go); else go(); }

    public void OpenAny(string p)
    {
        if (p.EndsWith(".raxa", StringComparison.OrdinalIgnoreCase)) { Guard(() => Run(L("Opening {0}", System.IO.Path.GetFileName(p)), _ => ProjectFile.Open(p), d => { Set.Used(p); Show(d); }, true)); return; }
        var dir = Directory.Exists(p) ? p : null; if (dir == null) { var n = System.IO.Path.GetFileName(p); if (n == "_zar" || n is "cache.dar" or "cache.qar" or "data.cnf" || n.Contains(".gcx") && Stage.Looks(System.IO.Path.GetDirectoryName(p)!)) dir = n == "_zar" ? p : System.IO.Path.GetDirectoryName(p); }
        if (dir != null && (File.Exists(dir) || IsStage(dir))) { OpenStage(dir); return; } if (dir != null || Imported.Known(p) || Imported.DiscEndings.Contains(System.IO.Path.GetExtension(p).ToLowerInvariant()) && Core.Formats.OldDisc.Open(p) is { } old && Closed(old)) { ImportFrom(p); return; } Say(L("RAXA does not know this kind of file: {0}", System.IO.Path.GetFileName(p)), Grade.Warning);
    }
    /// <summary>A PSP stage: it has a script or a packed stage file beside its models.</summary>
    static bool IsStage(string d) => Stage.Looks(d) && Directory.EnumerateFiles(d).Any(f => System.IO.Path.GetFileName(f) is var n && (n == "_zar" || n.StartsWith("scenerio.gcx")));

    public void OpenStage(string dir) => Guard(() => Run(L("Opening {0}", System.IO.Path.GetFileName(dir.TrimEnd('/', '\\'))), _ => { var notes = new List<string>(); var d = StageIo.Open(dir, notes); return (d, notes); }, r => { Set.Used(dir); Set.LastDir = System.IO.Path.GetDirectoryName(dir.TrimEnd('/', '\\')) ?? dir; Show(r.d); foreach (var n in r.notes) Say(n, Grade.Warning); Say(L("{0} is open: {1} faces, {2} collision faces.", r.d.Title, r.d.All<MeshObj>().Where(m => m.Role == Role.Level).Sum(m => m.Mesh.Count), r.d.All<ColObj>().Sum(c => c.Faces.Count)), Grade.Good); if (r.d.Base!.Plain) { var q = r.d.Base.GuessRegion(); r.d.Base.SetRegion(q); Say(L("These files are from the {0} version of the game.", q.ToUpperInvariant()), Grade.Info); } }, true));

    public void SaveProject(bool ask, Action? then = null)
    {
        if (Doc == null) return; if (ask || Doc.Path == null) { Pick(L("Save the project"), Need.Save, p => { if (!p.EndsWith(".raxa")) p += ".raxa"; Doc.Path = p; SaveProject(false, then); }, Doc.Title + ".raxa", [".raxa"]); return; }
        var d = Doc.Freeze(); var path = Doc.Path; int rev = Doc.Rev; Run(L("Saving"), _ => { ProjectFile.Save(d, path); return 0; }, _ => { Doc.SavedRev = rev; Set.Used(path); Say(L("Saved: {0}", System.IO.Path.GetFileName(path)), Grade.Good); try { File.Delete(Settings.At("autosave.raxa")); } catch (IOException) { } then?.Invoke(); }, true);
    }

    static bool Closed(IDisposable d) { d.Dispose(); return true; }
    (string path, List<string> stages, string find)? _oldDisc;
    public void ImportFrom(string p) => ImportFrom(p, null);

    /// <summary>A model and its pictures can come in one drop.</summary>
    public void Dropped(List<string> l)
    {
        static string End(string f) => System.IO.Path.GetExtension(f).ToLowerInvariant(); if (l.Count == 1 && Core.Sound.SoundFile.Kinds.Contains(End(l[0]))) { OpenMusic(l[0]); return; } bool Holder(string f) => Directory.Exists(f) || End(f) == ".zip" || PictureFile.Is(f);
        if (_import is { Models.Count: > 0 } && l.All(Holder)) { MorePictures(l); return; }
        var m = l.Where(f => !Directory.Exists(f) && Imported.SceneEndings.Contains(End(f))).ToList(); if (l.Count > 1 && m.Count == 1) { ImportFrom(m[0], null, l.Where(f => f != m[0] && Holder(f))); return; }
        if (l.All(f => PictureFile.Is(f) && !Directory.Exists(f))) { foreach (var f in l) ImportFrom(f); return; } foreach (var f in l.Take(8)) OpenAny(f);
    }

    /// <summary>The window of the import lists the missing pictures itself.</summary>
    static bool Lost(Imported im, string note) => im.Missing.Count > 0 && im.Models.Count > 0 && note.Contains(im.Missing[0]);

    /// <summary>Reads the open import again, with more places to look for its pictures.</summary>
    public void MorePictures(IEnumerable<string> where)
    {
        if (_import is not { } im) return; var more = im.More.Concat(where).Distinct().ToList(); Run(L("Reading {0}", System.IO.Path.GetFileName(im.Source.TrimEnd('/', '\\'))), _ => Imported.Open(im.Source, Set.Blender, more), n => { n.Scale = im.Scale; n.ZUp = im.ZUp; if (n.Models.Count == im.Models.Count) for (int i = 0; i < n.Models.Count; i++) n.Models[i].Take = im.Models[i].Take; foreach (var t in n.Notes.Take(6)) if (!Lost(n, t)) Say(t, Grade.Warning); _import = n; }, true);
    }
    public void ImportFrom(string p, string? stage, IEnumerable<string>? more = null) { if (PictureFile.Is(p) && !Directory.Exists(p)) { Try(() => AddPicture(p)); return; } if (stage == null && File.Exists(p)) { using var x = Core.Formats.OldDisc.Open(p); if (x != null) { _oldDisc = (p, [.. x.Stages], ""); return; } } _oldDisc = null; Run(L("Reading {0}", stage ?? System.IO.Path.GetFileName(p.TrimEnd('/', '\\'))), _ => stage != null ? Imported.OpenDisc(p, stage) : Imported.Open(p, Set.Blender, more), im => { foreach (var n in im.Notes.Take(6)) if (!Lost(im, n)) Say(n, Grade.Warning); if (im.Models.Count == 0 && im.Collision.Count == 0 && im.Lights == null && im.Zones.Count == 0) { if (im.Pictures.Count > 0 && Doc != null) { Doc.Begin(L("Import pictures")); foreach (var e in im.Pictures.Values) if (!Doc.Textures.ContainsKey(e.Code)) Doc.SetTexture(e.Code, Imported.Small(e.Pic, 128), e.Name, e.Colors); Say(L("{0} pictures added.", im.Pictures.Count), Grade.Good); Go(Step.Pictures); } else Say(L("There is nothing in it that RAXA can use."), Grade.Warning); return; } _import = im; _importOpt = new() { ReplaceLevel = false }; }, true); }

    // ---------------------------------------------------------------- edits of the selection
    public void Edit(string what, Action a, string? key = null) { if (Doc == null) return; Doc.Begin(what, key); try { a(); Mission.Sync(Doc); } catch (Exception e) when (Known(e)) { Doc.Cancel(); Fail(e); } }
    public IEnumerable<Item> Chosen => Sel.Ids.Select(i => Doc!.Find(i)).OfType<Item>();
    public void FrameSel() { var b = Box.Empty; if (Sel.InFaces && Sel.Faces.Count > 0 && Doc!.Find(Sel.One) is { } it) { foreach (var p in FacePoints(it)) b.Add(p); } else foreach (var i in Chosen) b.Add(i.Bounds()); if (b.IsEmpty) b = Doc!.Bounds(); Cam.Frame(b); }
    public void DeleteSel()
    {
        if (Sel.InFaces) { if (Sel.Faces.Count > 0) DeleteFaces(); return; } var l = Chosen.Where(i => !i.Locked && i is not PlaceObj && Loose(i)).ToList(); if (l.Count == 0) { if (Chosen.Any(i => i is ThingObj { Kind: ThingKind.Goal })) Say(L("The script needs its goals. They can be moved."), Grade.Warning); else if (Chosen.Any(i => i is GuardObj or RouteObj or ThingObj)) Say(L("The script chooses its soldiers and needs its routes. Make the list your own to take soldiers away."), Grade.Warning); else if (Chosen.Any(i => i is PlaceObj)) Say(L("Spawns and goals can be moved, but the game needs every one of them."), Grade.Warning); return; } Edit(L("Delete"), () => { foreach (var i in l) { if (i is ThingObj y && Mission.IsGear(y.Kind)) { Mission.DropGear(Doc!, y); continue; } if (i is ThingObj { Seat: 0 } t && Doc!.Mission is { } m) Doc.Mission = m with { Gone = [.. m.Gone, .. t.Runs] }; if (i is GuardObj g && g.Route >> 12 == Mission.NewRoute >> 12) foreach (var r in Doc!.All<RouteObj>().Where(r => r.R.Name == g.Route).ToList()) if (!Doc.All<GuardObj>().Any(o => o != g && o.Route == g.Route)) Doc.Remove(r.Id); Doc!.Remove(i.Id); } }); Sel.Clear();
    }
    /// <summary>Can be taken away: the script still needs its own soldiers and routes.</summary>
    bool Loose(Item i) => i is ThingObj { Kind: ThingKind.Goal } ? false : i is GuardObj || i is ThingObj y && Mission.IsGear(y.Kind) ? Doc!.Mission is null or { Own: true } : i is not RouteObj r || r.R.Name >> 12 == Mission.NewRoute >> 12 && !Doc!.All<GuardObj>().Any(g => g.Route == r.R.Name);
    public void HideSel() { var l = Chosen.ToList(); if (l.Count == 0) return; bool h = !l[0].Hidden; Edit(h ? L("Hide") : L("Show"), () => { var dirty = Doc!.Dirty; foreach (var i in l) Doc.Own<Item>(i.Id)!.Hidden = h; Doc.Dirty = dirty; }); }
    public void SelectAll() { if (Doc == null) return; if (Sel.InFaces && Doc.Find(Sel.One) is { } it) { int n = it is MeshObj m ? m.Mesh.Count : it is ColObj c ? c.Faces.Count : 0; Sel.Faces.Clear(); for (int i = 0; i < n; i++) Sel.Faces.Add(i); Sel.Rev++; return; } Sel.Set(Doc.Items.Where(i => !i.Hidden && !i.Locked && Fits(i, Step)).Select(i => i.Id)); }
    public void Duplicate()
    {
        if (Chosen.FirstOrDefault() is ThingObj { Kind: ThingKind.Barrel } kb && Doc!.Mission == null) { AddBarrel(kb.Pos + new V3(1000, -Mission.BarrelUp, 0)); return; }
        if (Chosen.FirstOrDefault() is ThingObj k0 && Mission.IsGear(k0.Kind) && Doc!.Mission is { Own: true } mg && mg.Gears.Find(g => g.Kind == k0.Kind) is { } kg) { if (Doc.All<ThingObj>().Count(t => t.Kind == k0.Kind) >= Mission.Most(k0.Kind)) { Say(L("The game's own stages have no more of these."), Grade.Warning); return; } int kid = 0; var ko = Doc.All<RouteObj>().FirstOrDefault(r => k0.OnRoute && r.R.Name == k0.Seat); var kl = ko is { R.Stops.Count: > 0 } ? ko.R.Stops[0].Look - ko.R.Stops[0].Pos : Item.Way(k0.Way); Edit(L("Duplicate"), () => kid = Mission.AddGear(Doc, kg, k0.Pos + new V3(1000, 0, 0), kl).Id); Sel.Set(kid); UseTool(Tool.Move); return; }
        if (Chosen.FirstOrDefault() is ThingObj l0 && Mission.IsLoot(l0.Kind)) { if (Doc!.All<ThingObj>().Count(t => t.Kind == l0.Kind) >= Mission.Most(l0.Kind)) { Say(L("The game's own stages have no more of these."), Grade.Warning); return; } int lid = 0; Edit(L("Duplicate"), () => lid = Mission.AddLoot(Doc, l0.Kind, l0.Pos + new V3(1000, 0, 0), l0.Loot).Id); Sel.Set(lid); UseTool(Tool.Move); return; }
        if (Chosen.FirstOrDefault() is GuardObj g0 && Doc!.Mission is { Own: true }) { int gid = 0; if (ChosenRoute() is { } gr) Edit(L("Duplicate"), () => { var c = gr.R.Clone(); c.Stops = c.Stops.ConvertAll(s => s with { Pos = s.Pos + new V3(1000, 0, 0), Look = s.Look + new V3(1000, 0, 0) }); gid = SoloMake.AddSoldier(Doc, new Kit(g0.Word, g0.Unit, g0.Type, g0.Weapon), c).g.Id; }); if (gid > 0) { Sel.Set(gid); UseTool(Tool.Move); } return; } var l = Chosen.Where(i => i is not (PlaceObj or ColObj { From: not 0 } or GuardObj or RouteObj or ThingObj)).ToList(); if (l.Count == 0) return; var ids = new List<int>(); Edit(L("Duplicate"), () => { foreach (var i in l) { var c = i.Copy(); c.Name = i.Name + " +"; c.Move(new V3(1000, 0, 1000)); if (c is MeshObj m) { m.Record = m.Record == -2 ? -2 : -1; m.Original = false; } if (c is CatchObj q) { q.Fresh(); q.Zone = Doc!.FreeId(0x86C700); q.Line = Doc.FreeId(0x28E100); } if (c is CornerObj k) k.C.Id = Doc!.FreeId(0x13000); if (c is LadderObj d) NewLadderIds(d); if (c is ZoneObj z) z.Changed(); ids.Add(Doc!.Add(c).Id); if (c is MeshObj { Collide: not ColMode.None } mm) ColMake.Update(Doc, mm); } }); Sel.Set(ids); UseTool(Tool.Move);
    }
    public void NewLadderIds(LadderObj l) => LadderObj.NewIds(Doc!, l);

    public void ToggleFaces() { if (Step is not (Step.Model or Step.Pictures or Step.Collision)) return; Sel.InFaces = !Sel.InFaces; Sel.Faces.Clear(); Sel.Rev++; if (Sel.InFaces && Doc!.Find(Sel.One) is not (MeshObj or ColObj)) { var i = Step == Step.Collision ? (Item?)Doc.All<ColObj>().Where(c => !c.Locked).MaxBy(c => c.Faces.Count) : Doc.All<MeshObj>().Where(m => m.Role == Role.Level).MaxBy(m => m.Mesh.Count); if (i != null) Sel.Set(i.Id); } }
    void Escape() { if (_tool is not (Tool.Select or Tool.Move or Tool.Turn or Tool.Scale)) { UseTool(Tool.Select); return; } if (Sel.InFaces && Sel.Faces.Count > 0) { Sel.Faces.Clear(); Sel.Rev++; } else if (Sel.InFaces) Sel.InFaces = false; else Sel.Clear(); }

    /// <summary>Kinds of items that belong to a step.</summary>
    public static bool Fits(Item i, Step s) => i switch { MeshObj m => s is Step.Model or Step.Pictures || s == Step.Effects && m.Role is Role.Prop or Role.Sky && s == Step.Effects, ColObj => s == Step.Collision, CatchObj or LadderObj or CornerObj => s == Step.Moves, ZoneObj => s == Step.Zones, ThingObj { Kind: ThingKind.Barrel } => s is Step.Zones or Step.Spawns, PlaceObj or GuardObj or RouteObj or ThingObj => s == Step.Spawns, LightObj => s == Step.Light, _ => false };

    public IEnumerable<V3> FacePoints(Item it) { foreach (var f in Sel.Faces) { if (it is MeshObj m && f < m.Mesh.Count) for (int k = 0; k < 3; k++) yield return V3.From(m.Mesh.P[3 * f + k]).Transform(m.Matrix); else if (it is ColObj c && f < c.Faces.Count) foreach (var p in c.Faces[f].V) yield return p; } }
    public void DeleteFaces() { var it = Doc!.Find(Sel.One); if (it == null || it.Locked) return; var f = Sel.Faces.ToHashSet(); Edit(L("Delete faces"), () => { if (it is MeshObj) { var m = Doc.Own<MeshObj>(it.Id)!; m.Mesh = m.Mesh.Where(t => !f.Contains(t)); m.Original = false; m.Touch(); if (m.Collide != ColMode.None) ColMake.Update(Doc, m); } else { var c = Doc.Own<ColObj>(it.Id)!; c.Faces = c.Faces.Where((_, i) => !f.Contains(i)).ToList(); c.Touch(); } }); Sel.Faces.Clear(); Sel.Rev++; }
    public void DetachFaces() { if (Doc!.Find(Sel.One) is not MeshObj it || Sel.Faces.Count == 0) return; var f = Sel.Faces.ToHashSet(); int id = 0; Edit(L("Detach faces"), () => { var m = Doc.Own<MeshObj>(it.Id)!; var n = (MeshObj)m.Copy(); n.Mesh = m.Mesh.Where(f.Contains); n.Name = m.Name + " part"; n.Original = false; m.Mesh = m.Mesh.Where(t => !f.Contains(t)); m.Original = false; m.Touch(); id = Doc.Add(n).Id; }); Sel.InFaces = false; Sel.Set(id); }
}
