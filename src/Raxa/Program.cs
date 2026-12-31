// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core;
using Raxa.Core.Exchange;
using Raxa.Core.Scene;

namespace Raxa;

static class Program
{
    const string Usage = """
        RAXA, map editor for Metal Gear Solid: Portable Ops and Portable Ops Plus

          RAXA [file or folder]                 open it in the window
          RAXA --info   STAGE                   what a stage holds
          RAXA --check  STAGE                   what would go wrong in the game
          RAXA --export STAGE_OR_PROJECT DIR    every file for US, EU and JP
          RAXA --model  STAGE_OR_PROJECT FILE   .glb, .fbx or .obj for Blender
          RAXA --ui     ACTIONS.txt [WxH]       play a list of actions in the window (tests, pictures)
        """;

    [STAThread]
    static int Main(string[] a)
    {
        if (a.Length > 0 && a[0].StartsWith("--") && a[0] != "--ui") return Tool(a);
        try
        {
            UiTest? t = null; int w = 1500, h = 900; if (a.Length > 1 && a[0] == "--ui") { t = new UiTest(File.ReadAllLines(a[1])); if (a.Length > 2) { var p = a[2].Split('x'); w = int.Parse(p[0]); h = int.Parse(p[1]); } } using var win = App.Window(false, w, h); var app = new App(win) { Test = t }; if (t == null && a.Length > 0) app.Later(() => app.OpenAny(Path.GetFullPath(a[0]))); app.Loop(); if (t == null) return 0; foreach (var l in t.Report) Console.WriteLine(l); foreach (var (x, g) in app.Log) if (g == Grade.Error) Console.WriteLine("error: " + x); return t.Failed ? 1 : 0;
        }
        catch (Exception e) when (e is OpenTK.Windowing.GraphicsLibraryFramework.GLFWException or DllNotFoundException or InvalidOperationException && a.Length < 2) { var m = $"RAXA cannot open its window: {e.Message}\nIt needs OpenGL 3.3. A new graphics driver usually helps."; Console.Error.WriteLine(m); try { File.WriteAllText(Settings.At("log.txt"), e.ToString()); } catch (IOException) { } if (OperatingSystem.IsWindows()) MessageBox(0, m, "RAXA", 0x10); return 2; }
    }
    [System.Runtime.InteropServices.DllImport("user32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int MessageBox(nint w, string t, string c, uint k);
    [System.Runtime.InteropServices.DllImport("kernel32")] static extern bool AttachConsole(int p);

    static MapDoc Load(string p, List<string> notes) => p.EndsWith(".raxa") ? ProjectFile.Open(p) : StageIo.Open(p, notes);

    /// <summary>Bodies, weapons and motions that a mission takes from other stages come from the discs that RAXA knows, or from the one on the command line.</summary>
    static void Donors(string[] a)
    {
        var paths = a.Where(x => x.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".cso", StringComparison.OrdinalIgnoreCase)).Concat(Settings.Load().Discs).Where(File.Exists).Distinct().ToList(); var had = new Dictionary<(string, string), Stage?>();
        Arsenal.Source = (game, region, stage) => { foreach (var p in paths) { if (had.TryGetValue((p, stage), out var o)) { if (o != null) return o; continue; } using var d = new Core.Formats.Disc(p); if (d.Game != game || region != "" && d.Region != region) continue; had[(p, stage)] = o = d.Open(stage) is { } s ? Arsenal.Part(s) : null; if (o != null) return o; } return null; };
    }

    static int Tool(string[] a)
    {
        Donors(a);
        if (OperatingSystem.IsWindows()) { AttachConsole(-1); Console.SetOut(new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true }); } var notes = new List<string>(); void Out() { foreach (var n in notes) Console.WriteLine(n); notes.Clear(); }
        try
        {
            switch (a[0])
            {
                case "--info" when a.Length > 1: { var d = Load(a[1], notes); Out(); Console.WriteLine($"{d.Title}: module {d.Base?.Module}, regions {(d.Base == null ? "none" : string.Join(" ", d.Base.Has3))}"); foreach (var g in d.Items.GroupBy(i => i.GetType().Name)) Console.WriteLine($"  {g.Key[..^3]} {g.Count()}"); return 0; }
                case "--check" when a.Length > 1: { var d = Load(a[1], notes); Out(); var r = Checks.Run(d); foreach (var f in r.Findings) Console.WriteLine($"{f.Grade}: {f.Text}"); foreach (var b in r.Budgets) Console.WriteLine($"  {b.Name}: {b.Used} of {b.Limit} ({b.Share:0 %})"); return r.Errors > 0 ? 1 : 0; }
                case "--export" when a.Length > 2: { var d = Load(a[1], notes); Out(); var made = Exporter.Run(d, a[2], new(), notes); Out(); foreach (var m in made) Console.WriteLine(m); return 0; }
                case "--model" when a.Length > 2: { var d = Load(a[1], notes); Out(); var o = new Export.Options { Collision = true, Zones = true, Places = true, Props = true }; if (a[2].EndsWith(".obj")) Export.Obj(d, o, a[2]); else File.WriteAllBytes(a[2], a[2].EndsWith(".fbx") ? Export.Fbx(d, o) : Export.Glb(d, o)); return 0; }
                case "--test" when a.Length > 3: { var d = Load(a[1], notes); Out(); if (d.Base is { Plain: true } b) b.SetRegion(b.GuessRegion()); using var disc = new Core.Formats.Disc(a[2]); bool match = a.Contains("--match"); var r = GameTest.Install(d, disc, null, default, !match, a[3]); Console.WriteLine(match ? $"{r.iso}: FREE VS in the title menu plays {r.slot}" : $"{r.iso}: starts straight in {r.slot}"); return 0; }
                default: Console.WriteLine(Usage); return a[0] is "--help" ? 0 : 2;
            }
        }
        catch (Exception e) when (e is FormatException or IOException or UnauthorizedAccessException or ArgumentException) { Out(); Console.Error.WriteLine("RAXA: " + Tr.Why(e)); return 2; }
    }
}
