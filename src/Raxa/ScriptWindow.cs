// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using ImGuiNET;
using Raxa.Core;
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using Raxa.Ui;

namespace Raxa;

/// <summary>What the known commands do, in words. Used as remarks in the script window and for the list of commands.</summary>
static class ScriptHelp
{
    public static readonly Dictionary<uint, (string title, string help)> Known = new()
    {
        [0x1E8D55] = (L("scenery"), L("scenery: -m or -X model, -p place, -r turn, -s size in percent, -l light file, -R turn per tick")), [0x79CD8F] = (L("moving picture"), L("model with a moving picture: -m model, -p place, -s speed of the picture")),
        [0x6E568B] = (L("map model"), L("the map itself: -X model, -l light file")), [0xDDE914] = (L("fog"), L("fog: -n where it starts, -f where it is full, -r colour, -l least and most")), [0x91818C] = (L("background colour"), L("colour behind everything: -r red green blue")),
        [0x71E7D6] = (L("light on people"), L("light on people: -d direction, -c colour, -a light from everywhere")), [0xB6E4D4] = (L("view distance"), L("how far the game draws: -f distance")), [0xD00676] = (L("ladder"), L("ladder: foot, top, place, height and turn")),
        [0x6833D7] = (L("ladder on the mini map"), L("ladder sign on the mini map: -p place and top")), [0xBFC6FF] = (L("mini map"), L("mini map")), [0x8B442F] = (L("mini map"), L("mini map of a single player stage: -m picture, -b frame")), [0xC885A5] = (L("ground kinds"), L("what a kind of ground does: dust, sparks and colour of the effects")),
        [Mission.PlayerClass] = (L("player"), L("the player: -m body, -p place, -d turn")), [Mission.StartClass] = (L("player start"), L("where the player starts: -p place, -r turn, 65536 is a full circle")), [Mission.SoldierClass] = (L("soldier"), L("a soldier: -r route and stop, -i how far, how wide and how high he sees, -h how far he hears, -e body and weapon")),
        [Mission.UnitClass] = (L("unit of soldiers"), L("a unit of soldiers: -t kind of body to load, -u routine that places them")), [Mission.EnemyClass] = (L("alert rules"), L("how the soldiers act together: -a range of the alarm, -T times of alert, evasion and caution, -u routine that sets up the units")),
        [Mission.ActorClass] = (L("model"), L("a model of its own: -m model, -p place, -r turn in degrees, -T named place instead")), [Mission.SolidClass] = (L("solid part"), L("collision that can move: -c part of the collision file, -p place, -r turn")), [Mission.DoorClass] = (L("door"), L("a door: -m model, -e named place, -P zone that opens it")),
        [Mission.CrateClass] = (L("breakable thing"), L("a thing that breaks: -E or -m model, -e named place, -B box, -c its collision, -x routine that runs then")), [Mission.PickupClass] = (L("item"), L("an item to pick up: -s named place or -p place, -i item number, -n how many")),
        [Mission.PlaceClass] = (L("named place"), L("puts the place with this name into three variables")), [0x76A731] = (L("turn of a place"), L("gives the turn of the place with this name")), [0x2AAE52] = (L("random number"), L("random number from 0 up to one less than this")),
        [Hash.Str24("foreach")] = (L("list"), L("runs the block for every row: -a values in a row, -r rows, -d the values, they arrive as $1 $2 ...")), [Hash.Str24("while")] = (L("loop"), L("runs the block as long as the condition holds")), [Hash.Str24("delay")] = (L("delay"), L("waits -t ticks, then runs the block; 60 ticks are a second")),
        [Hash.Str24("varsave")] = (L("save"), L("keeps the variables in the saved game")), [Hash.Str24("assert")] = (L("test"), L("test of the makers, does nothing in the game")), [0xD8F933] = (L("item table"), L("table of items and weapons")), [0x987AA3] = (L("body table"), L("table of bodies: life, stamina and skills")),
        [0x4362E6] = (L("weapon ranges"), L("from how far a soldier shoots, for each kind of weapon")),
    };
    static readonly Dictionary<uint, string> Words = new()
    {
        [GclRun.Trap] = L("runs the block when somebody (28dce6 is the player) enters or leaves the zone; $3 says which"), [GclRun.Zone] = L("runs the block when the player does something in the zone"), [GclRun.Mesg] = L("sends a message to a thing made before"), [GclRun.CallCmd] = L("calls the routine that a variable holds"), [GclRun.Print] = L("remark of the makers, does nothing in the game"),
    };
    public static uint ClassOf(Tok t) => t.Kind == 0x60 && t.Cmd is GclRun.Command or GclRun.Chara && t.Args.Count > 0 && t.Args[0].Kind == 6 ? t.Args[0].Hash : 0;
    public static string? Note(Tok t) => t.Kind != 0x60 ? null : ClassOf(t) is var c and not 0 && Known.TryGetValue(c, out var k) ? L(k.help) : Words.TryGetValue(t.Cmd, out var w) ? L(w) : null;
    static string L(string s, params object[] a) => Tr.T(s, a);
}

sealed partial class App
{
    sealed class Section { public string Head = "", Text = "", Title = ""; }
    string _scriptName = ""; string? _scriptErr; readonly List<Section> _sections = []; int _section; string _scriptFind = ""; bool _scriptOpen;

    void LoadScript(string name)
    {
        var d = Doc!; _scriptName = name; _scriptErr = null; _sections.Clear(); _section = 0;
        try
        {
            var g = new Gcx(d.Base!.Files[name]); if (d.Texts.TryGetValue(name, out var t)) Gcl.Apply(g, t); var text = Gcl.Write(g, ScriptHelp.Note); int k = 0;
            foreach (var part in text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries)) { var body = k < g.Body.Count ? g.Body[k].Args : g.Main; k++; var known = new List<string>(); void Look(List<Tok> l) { foreach (var x in l) { if (ScriptHelp.ClassOf(x) is var c and not 0 && ScriptHelp.Known.TryGetValue(c, out var e) && !known.Contains(e.title) && known.Count < 4) known.Add(e.title); Look(x.Args); Look(x.Opts); } } Look(body); var head = part[..part.IndexOf(' ', part.StartsWith("proc") ? 5 : 0)]; _sections.Add(new() { Head = head, Text = part.TrimEnd(), Title = string.Join(", ", known.Select(x => L(x))) }); }
            _section = _sections.Count - 1; if (g.ReadOnly) _scriptErr = L("this script can only be read");
        }
        catch (Exception e) when (Known(e)) { _scriptErr = Tr.Why(e); }
    }

    void ScriptWindow(Vector2 size)
    {
        var d = Doc!; if (d.Base == null) { _scriptOpen = false; return; } float k = Theme.S; ImGui.SetNextWindowSize(new(MathF.Min(1240 * k, size.X * .9f), size.Y * .85f), ImGuiCond.Appearing); ImGui.SetNextWindowPos(size / 2, ImGuiCond.Appearing, new(.5f)); ImGui.PushStyleColor(ImGuiCol.Text, Theme.White); ImGui.PushFont(Theme.Bold); bool shown = ImGui.Begin(Loc.Show(L("Stage script")) + "###script", ref _scriptOpen, ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoSavedSettings); ImGui.PopFont(); ImGui.PopStyleColor(); if (!shown) { ImGui.End(); return; }
        if (ImGui.IsWindowFocused(ImGuiFocusedFlags.ChildWindows) && ImGui.IsKeyPressed(ImGuiKey.Escape, false) && !ImGui.IsAnyItemActive()) _scriptOpen = false; if (_sections.Count == 0 && _scriptErr == null || !d.Base.Files.ContainsKey(_scriptName)) LoadScript(d.Base.Files.ContainsKey(_scriptName) ? _scriptName : d.Base.Scripts[0]);
        foreach (var n in d.Base.Scripts) { if (W.Btn(n, false, 0, null, true, _scriptName == n)) LoadScript(n); W.Same(); }
        if (W.Btn(L("Keep the changes"), true, 0, null, _sections.Count > 0)) try { var g = new Gcx(d.Base.Files[_scriptName]); var text = string.Join("\n\n", _sections.Select(s => s.Text)) + "\n"; Gcl.Apply(g, text); g.Write(); var n = _scriptName; Edit(L("Stage script"), () => { d.Texts[n] = text; d.Dirty |= Part.Script; }); _scriptErr = null; Say(L("The script is kept and goes into the next export."), Grade.Good); } catch (Exception e) when (Known(e)) { _scriptErr = e.Message; Locate(e.Message); }
        W.Same(); if (d.Texts.ContainsKey(_scriptName) && W.Btn(L("Back to the original"))) { var n = _scriptName; Edit(L("Stage script"), () => d.Texts.Remove(n)); LoadScript(n); } W.Same(); if (W.Btn(L("Language of the script"), false, 0, null, true, _scriptGuide)) _scriptGuide = !_scriptGuide;
        if (_scriptErr != null) W.Para(_scriptErr, 0, Theme.Bad); ImGui.BeginChild("##procs", new(330 * k, 0)); W.Search("##find", ref _scriptFind); ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, default(Vector2)); ImGui.BeginChild("##list");
        for (int i = _sections.Count - 1; i >= 0; i--) { var s = _sections[i]; if (_scriptFind.Length > 0 && !s.Text.Contains(_scriptFind, StringComparison.OrdinalIgnoreCase) && !s.Title.Contains(_scriptFind, StringComparison.OrdinalIgnoreCase)) continue; if (W.Line("sec" + i, (s.Head == "main" ? L("Start of the stage") : s.Head) + (s.Title.Length > 0 ? ": " + s.Title : ""), i == _section, null, false, null, 0, 23, 0, null, true, true)) _section = i; } ImGui.Dummy(default); ImGui.EndChild(); ImGui.PopStyleVar(); ImGui.EndChild(); ImGui.SameLine(0, 8 * k); ImGui.BeginChild("##text");
        if (_scriptGuide) Guide(); else W.Hint(L("The part 'Start of the stage' runs first and calls the others by proc_ and number. A line is one command; the text after // explains it. This file belongs to one region: commands for all three go into the box 'Own commands'."));
        if (_section < _sections.Count) { ImGui.PushFont(Theme.Mono); ImGui.PushStyleColor(ImGuiCol.Text, Theme.FieldText); ImGui.InputTextMultiline("##script" + _section, ref _sections[_section].Text, 4 << 20, new(-1, -1), ImGuiInputTextFlags.AllowTabInput); ImGui.PopStyleColor(); ImGui.PopFont(); } ImGui.EndChild(); ImGui.End();
    }
    bool _scriptGuide;
    void Guide()
    {
        foreach (var t in new[] { L("proc_12 5 'IRON_A' calls routine 12 with two values; there they are $1 and $2. $0 is what the last call gave back."), L("$stage_040_int is a variable of this stage, $game_ and $save_ belong to the saved game. %1 is a variable of one routine only."), L("if (a == b) { } elseif (c) { } else { }  and  switch $1 { case 1 { } default { } }  as in other languages. Every operation stands in its own brackets."), L("command and chara make or set something: the word after them says what, -p 1 2 3 are its options. h123456 is a name that only the game knows, 'IRON_A' a known one."), L("@12 is routine 12 as a value, text:5 is text 5 of the game, 60 ticks are a second, 65536 is a full circle, 1000 is one metre.") }) W.Hint(t);
    }
    /// <summary>Opens the part of the script that holds the line of an error.</summary>
    void Locate(string error) { var m = System.Text.RegularExpressions.Regex.Match(error, @"\d+"); if (!m.Success || !int.TryParse(m.Value, out int line)) return; for (int i = 0; i < _sections.Count; i++) { int n = _sections[i].Text.Count(c => c == '\n') + 2; if (line <= n) { _section = i; _scriptErr = $"{_sections[i].Head}, " + error.Replace(m.Value, line.ToString()); return; } line -= n; } }
}
