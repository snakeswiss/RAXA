// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using ImGuiNET;
using Raxa.Core;
using Raxa.Core.Scene;
using Raxa.Ui;

namespace Raxa;

/// <summary>Memory of the stage on a PSP: gauge in the foot line and the list behind it. Counted anew in the background after every change.</summary>
sealed partial class App
{
    Memory? _mem; string? _memWhy; int _memRev = -1, _memSeen = -1; MapDoc? _memDoc; double _memAt; Task? _memTask; bool _memOpen;

    void CountMemory()
    {
        var d = Doc!; if (_memDoc != d) { _memDoc = d; _mem = null; _memWhy = null; _memRev = _memSeen = -1; } if (d.Rev != _memSeen) { _memSeen = d.Rev; _memAt = Now + (_mem == null ? 0 : 1.2); } if (_memRev == d.Rev || Now < _memAt || _memTask is { IsCompleted: false } || Working || _grab >= 0) return;
        _memRev = d.Rev; var f = d.Freeze(); int rev = _memRev;
        _memTask = Task.Run(() =>
        {
            Memory? m = null; string? why = null; try { var o = new StageIo.SaveOptions(); o.Collision.MaxSize = int.MaxValue; m = Memory.Of(f, f.Dirty == 0 && f.Music.Count == 0 && f.Base != null ? f.Base : StageIo.Apply(f, o, [])); } catch (Exception e) when (e is FormatException or ArgumentException or InvalidOperationException) { why = Tr.Why(e); }
            _later.Enqueue(() => { if (_memDoc == d) { _mem = m; _memWhy = why; } });
        });
    }

    static string Kb(int n) => $"{(n < 0 ? "-" : "")}{Math.Abs(n) / 1024}K";
    static Vector4 MemoryColor(Memory m) => m.Grade switch { Grade.Error => Theme.C(0xC02A2A), Grade.Warning => Theme.C(0xA87410), _ => Theme.C(0x4F7F2A) };

    /// <summary>Draws left of "right"; gives the width it took.</summary>
    float MemoryGauge(Vector2 right, float h)
    {
        CountMemory(); float k = Theme.S, w = 236 * k; if (ImGui.GetIO().DisplaySize.X < 1100 * k) return 0; var dl = ImGui.GetWindowDrawList(); var a = new Vector2(right.X - w, right.Y); W.Seen["memory"] = (a, new(right.X - 20 * k, right.Y + h)); uint white = 0xFFFFFFFF; W.Fit(dl, Theme.Small, a + new Vector2(0, 4 * k), 90 * k, 16 * k, white, W.V(W.Up(L("Memory"))));
        var q = a + new Vector2(0, 23 * k); var e = new Vector2(right.X - 20 * k, q.Y + 15 * k); dl.AddRectFilled(q, e, Theme.X(0, .55f)); if (_mem is { } m) { float x = q.X + (e.X - q.X) * Math.Clamp((float)m.Used / m.Heap, .01f, 1); dl.AddRectFilled(q, new(x, e.Y), Theme.U(MemoryColor(m))); float lim = q.X + (e.X - q.X) * (1 - (float)m.Wanted / m.Heap); dl.AddLine(new(lim, q.Y), new(lim, e.Y), Theme.X(0xFFFFFF, .85f), MathF.Max(1, k)); W.Fit(dl, Theme.Small, a + new Vector2(70 * k, 4 * k), w - 90 * k, 16 * k, white, W.V($"{L("used")} {Kb(m.Used)}  {L("free")} {Kb(m.Free)}"), 1, false); } else W.Fit(dl, Theme.Small, q, e.X - q.X, 15 * k, white, _memWhy != null ? "-" : "...", .5f, false);
        ImGui.SetCursorPos(a); if (ImGui.InvisibleButton("##mem", new(w - 10 * k, h))) _memOpen = true; if (ImGui.IsItemHovered()) { ImGui.SetMouseCursor(ImGuiMouseCursor.Hand); W.SetHelp(L("Memory"), L("What the stage takes in a PSP-1000. The white line is the limit that leaves enough for players, shots and effects. Click for the list.")); } return w;
    }

    void MemoryWindow(Vector2 size)
    {
        if (!Dialog(L("Memory of the stage"), size, 600, 0, ref _memOpen)) return;
        if (_mem is not { } m) W.Para(_memWhy ?? L("Counting ..."));
        else
        {
            void Row(string t, int n) { if (n != 0) W.Bar(t, (double)n / m.Heap, Kb(n)); }
            W.Label(m.Grade switch { Grade.Error => L("Too full: the game would stop."), Grade.Warning => L("Tight: it can work, but nothing is left for long matches with many players."), _ => L("Enough room.") }, m.Grade switch { Grade.Error => Theme.Bad, Grade.Warning => Theme.Warm, _ => Theme.Good }, Theme.Page);
            W.Info(L("Memory the game gives a stage"), Kb(m.Heap)); W.Info(L("used"), Kb(m.Used)); W.Info(L("free"), Kb(m.Free)); if (m.Regions.Count > 1) W.Info(L("free, by region"), string.Join("   ", m.Regions.Select(r => $"{r.Region.ToUpperInvariant()} {Kb(r.Free)}"))); W.Info(L("Largest free piece, about"), Kb(m.Largest)); W.Info(L("Should stay free"), Kb(m.Wanted)); W.Head(L("What takes it"));
            Row(L("Models"), m.Model); Row(L("Pictures"), m.Pictures); Row(L("Collision"), m.Collision); Row(L("Soldier paths"), m.Paths); Row(L("Script"), m.Script); Row(L("Sounds, light and other files"), m.Other); Row(L("Placed objects and drawing lists"), m.Objects); Row(m.Solo ? L("Soldiers added or taken away") : L("Soldiers"), m.Soldiers); Row(L("The game itself"), m.Game); W.Gap();
            W.Hint((m.Solo ? L("One more soldier takes {0} KB.", Memory.PerSoldier / 1024) : L("Every player that joins takes up to {0} KB.", Memory.PerPlayer / 1024)) + " " + (m.Measured ? L("The part of the game itself was measured in the running game with this base stage.") : L("This base stage was not measured: the part of the game itself is the middle value of all stages.")) + " " + L("A PSP-1000 has 32 MB, but the game hands a stage only the amount above; later models give no more. The count is right to about 50 KB."));
            if (m.Grade != Grade.Good) { W.Head(L("How to make room")); W.Para(L("Smaller pictures or fewer colours, fewer faces in the model, a simpler collision, fewer copies of props, no props that nobody sees.")); }
        }
        W.Gap(8); if (W.Btn(L("Close"), true)) _memOpen = false; EndDialog();
    }
}
