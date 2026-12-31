// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using System.Numerics;
using ImGuiNET;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Desktop;
using Raxa.Core.Exchange;
using Raxa.Core.Scene;
using Raxa.Ui;

namespace Raxa;

/// <summary>Plays a list of actions and takes pictures: for the tests and for the pictures of the manual.</summary>
sealed class UiTest(string[] lines)
{
    readonly Queue<string> _q = new(lines.Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#')); int _wait; Vector2 _m = new(-100, -100); readonly Queue<Action<ImGuiIOPtr>> _acts = new(); string? _shot; public bool Failed; public readonly List<string> Report = [];

    public void Before(App a, ImGuiLayer g)
    {
        g.Fake = true; var io = ImGui.GetIO(); if (_acts.TryDequeue(out var act)) { act(io); return; } if (_shot != null) return; if (_wait > 0) { _wait--; return; } if (a.Working) return; if (!_q.TryDequeue(out var l)) return; int s = l.IndexOf(' '); var c = s < 0 ? l : l[..s]; var r = s < 0 ? "" : l[(s + 1)..].Trim(); float F(string x) => float.Parse(x, CultureInfo.InvariantCulture);
        try
        {
            switch (c)
            {
                case "open": a.OpenAny(r); break; case "lang": a.SetLang(r); break; case "wait": _wait = int.Parse(r); break; case "step": a.Go((Step)(int.Parse(r) - 1)); break; case "shot": _shot = r; break; case "click": Click(At(r)); break; case "double": Click(At(r)); Click(At(r)); break; case "hover": { var p = At(r); _acts.Enqueue(io => io.AddMousePosEvent(p.X, p.Y)); break; }
                case "at": { var p = r.Split(' '); var v = W.Seen["view"]; Click(v.a + (v.b - v.a) * new Vector2(F(p[0]), F(p[1]))); break; } case "drag": { var p = r.Split(' ').Select(F).ToArray(); var v = W.Seen["view"]; var x = v.a + (v.b - v.a) * new Vector2(p[0], p[1]); var y = v.a + (v.b - v.a) * new Vector2(p[2], p[3]); _acts.Enqueue(i => i.AddMousePosEvent(x.X, x.Y)); _acts.Enqueue(_ => { }); _acts.Enqueue(i => i.AddMouseButtonEvent(0, true)); for (int k = 1; k <= 8; k++) { var q = Vector2.Lerp(x, y, k / 8f); _acts.Enqueue(i => i.AddMousePosEvent(q.X, q.Y)); } _acts.Enqueue(i => i.AddMouseButtonEvent(0, false)); break; }
                case "key": Key(r, 1); break; case "hold": { var p = r.Split(' '); Key(p[0], int.Parse(p[1])); break; } case "type": _acts.Enqueue(i => i.AddInputCharactersUTF8(r)); break; case "call": Call(a, r); break; case "cam": { var p = r.Split(' ').Select(F).ToArray(); a.Cam.Focus = new(p[0], p[1], p[2]); a.Cam.Dist = p[3]; a.Cam.Yaw = p[4]; a.Cam.Pitch = p[5]; break; }
                case "expect": { bool ok = Expect(a, r, out var got); Report.Add($"{(ok ? "ok  " : "FAIL")} {r}{(ok ? "" : "  got " + got)}"); Failed |= !ok; break; } case "say": Report.Add(r); break; default: throw new ArgumentException("unknown action " + c);
            }
        }
        catch (Exception e) when (e is KeyNotFoundException or ArgumentException or FormatException or InvalidOperationException) { Report.Add($"FAIL {l}: {e.Message}"); Failed = true; }
        Vector2 At(string n) { if (n.EndsWith("*")) { var k = W.Seen.Keys.FirstOrDefault(q => q.StartsWith(n[..^1])); if (k != null) n = k; } if (!W.Seen.TryGetValue(n, out var b) && !W.Seen.TryGetValue(App.L(n), out b)) throw new KeyNotFoundException("not on the screen: " + n + "  (" + string.Join(", ", W.Seen.Keys.Take(60)) + ")"); return (b.a + b.b) / 2; }
        void Click(Vector2 p) { _acts.Enqueue(i => i.AddMousePosEvent(p.X, p.Y)); _acts.Enqueue(_ => { }); _acts.Enqueue(i => i.AddMouseButtonEvent(0, true)); _acts.Enqueue(i => i.AddMouseButtonEvent(0, false)); _acts.Enqueue(_ => { }); }
        void Key(string k, int n) { var parts = k.Split('+'); var key = Enum.Parse<ImGuiKey>(parts[^1]); bool ctrl = parts.Contains("Ctrl"), shift = parts.Contains("Shift"); _acts.Enqueue(i => { if (ctrl) i.AddKeyEvent(ImGuiKey.ModCtrl, true); if (shift) i.AddKeyEvent(ImGuiKey.ModShift, true); i.AddKeyEvent(key, true); }); for (int j = 0; j < n; j++) _acts.Enqueue(_ => { }); _acts.Enqueue(i => { i.AddKeyEvent(key, false); if (ctrl) i.AddKeyEvent(ImGuiKey.ModCtrl, false); if (shift) i.AddKeyEvent(ImGuiKey.ModShift, false); }); _acts.Enqueue(_ => { }); }
    }

    static void Call(App a, string r)
    {
        var p = r.Split(' ', 2); var x = p.Length > 1 ? p[1] : ""; switch (p[0]) { case "new": a.NewDialog(); break; case "settings": a.OpenSettings(); break; case "trygame": a.TryGame(); break; case "walk": a.StartWalk(); break; case "collision": a.MakeCollision(); break; case "catches": a.FindCatches(); break; case "addfinds": a.AddFinds(); break; case "corners": a.FindCorners(); break; case "places": a.SuggestPlaces(); break; case "check": a.CheckMap(); break; case "solo": a.SoloDialog(); break; case "minimap": a.DrawMiniMap(); break; case "export": a.ExportDialog(); break; case "savemodel": a.SaveModel(x); break; case "project": a.Doc!.Path = x; a.SaveProject(false); break; case "picture": a.AddPicture(x); break; case "base": a.SetBase(x); break; case "import": a.ImportFrom(x); break; case "undo": a.Undo(); break; case "redo": a.Redo(); break; case "select": a.Sel.Set(a.Doc!.Items.First(i => i.Name == x).Id); break; case "selectfirst": a.Sel.Set(a.Doc!.Items.First(i => i.GetType().Name == x && !i.Hidden).Id); break; case "none": a.Sel.Clear(); break; case "frame": a.FrameSel(); break; case "shade": a.View.Shade = Enum.Parse<Render.Shade>(x); break; case "exportto": a.ExportTo(x); break; case "sky": a.MakeSky(PictureFile.Read(x), "test"); break; case "saved": a.Doc!.SavedRev = a.Doc.Rev; break; default: throw new ArgumentException("unknown call " + p[0]); }
    }

    static bool Expect(App a, string r, out string got)
    {
        var p = r.Split(' '); double v = p[0] switch { "faces" => a.Doc!.All<MeshObj>().Where(m => m.Role == Role.Level).Sum(m => m.Mesh.Count), "colfaces" => a.Doc!.All<ColObj>().Sum(c => c.Faces.Count), "items" => a.Doc!.Items.Count, "zones" => a.Doc!.All<ZoneObj>().Count(), "catches" => a.Doc!.All<CatchObj>().Count(), "ladders" => a.Doc!.All<LadderObj>().Count(), "corners" => a.Doc!.All<CornerObj>().Count(), "lamps" => a.Doc!.All<LightObj>().Count(), "models" => a.Doc!.All<MeshObj>().Count(), "pictures" => a.Doc!.Textures.Count, "chosen" => a.Sel.Ids.Count, "chosenfaces" => a.Sel.Faces.Count, "errors" => a.Log.Count(l => l.g == Grade.Error), "missing" => Loc.Missing.Count, "walking" => a.Walking ? 1 : 0, "dirty" => (int)a.Doc!.Dirty, "file" => File.Exists(p[^1]) ? 1 : 0, _ => throw new ArgumentException("unknown value " + p[0]) };
        got = v.ToString(CultureInfo.InvariantCulture) + (p[0] == "missing" ? " " + string.Join(" | ", Loc.Missing.Take(5)) : p[0] == "errors" ? " " + a.Log.LastOrDefault(l => l.g == Grade.Error).t : ""); double w = double.Parse(p[2], CultureInfo.InvariantCulture); return p[1] switch { "=" => v == w, ">" => v > w, "<" => v < w, _ => throw new ArgumentException("unknown sign") };
    }

    /// <summary>True when the list is at its end.</summary>
    public bool After(App a, NativeWindow w)
    {
        if (_shot != null && !a.Working) { if (a.Scene.Busy) return false; if (++_hold < 4) return false; _hold = 0; var s = w.FramebufferSize; var b = new byte[4 * s.X * s.Y]; GL.PixelStore(PixelStoreParameter.PackAlignment, 1); GL.ReadBuffer(ReadBufferMode.Back); GL.ReadPixels(0, 0, s.X, s.Y, PixelFormat.Rgba, PixelType.UnsignedByte, b); var o = new byte[b.Length]; for (int y = 0; y < s.Y; y++) System.Buffer.BlockCopy(b, 4 * s.X * (s.Y - 1 - y), o, 4 * s.X * y, 4 * s.X); for (int i = 3; i < o.Length; i += 4) o[i] = 255; File.WriteAllBytes(_shot, PictureFile.Png(new Picture(s.X, s.Y, o))); _shot = null; } return _q.Count == 0 && _acts.Count == 0 && _wait == 0 && !a.Working && _shot == null;
    }
    int _hold;
}
