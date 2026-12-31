// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using ImGuiNET;
using Raxa.Core;
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using Raxa.Render;
using Raxa.Ui;

namespace Raxa;

/// <summary>Single player stages: soldiers, routes, start, truck and what the script makes.</summary>
sealed partial class App
{
    /// <summary>The open stage is a single player stage.</summary>
    public static bool Solo;
    int _soldiers = 6;

    static string KitTitle(int unit, int type, int weapon) => L("Body {0}, weapon {1}, unit {2}", type, weapon, unit);
    public static string ThingTitle(ThingKind k) => k switch { ThingKind.Start => L("Player start"), ThingKind.Truck => L("Delivery truck"), ThingKind.Door => L("Door"), ThingKind.Crate => L("Breakable thing"), ThingKind.Pickup => L("Item"), ThingKind.Actor => L("Model"), ThingKind.Solid => L("Solid part"), ThingKind.Marker => L("Marker"), _ => L("Thing") };

    void SoloList(List<Item> l)
    {
        void Group(string id, string t, IEnumerable<Item> g, Vector4 c) { var q = g.ToList(); if (q.Count == 0) return; bool open = W.Fold(id, $"{t}  {q.Count}", c); W.Seen["list:" + id] = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax()); if (!open) return; for (int i = 0; i < q.Count; i++) ItemRow(q[i], q, i); }
        Group("s0", L("Start and places of the script"), l.Where(i => i is PlaceObj && !PlaceNames.Find(((PlaceObj)i).P.Name, out _, out _) && (!i.Hidden || Sel.Has(i.Id)) || i is ThingObj { Kind: ThingKind.Start }), Theme.C(0xFFE27A)); Group("s1", L("Soldiers"), l.Where(i => i is GuardObj), Theme.C(0xFFC4BC));
        Group("s2", L("Routes"), l.Where(i => i is RouteObj), Theme.C(0xFFC4BC)); foreach (var g in l.OfType<ThingObj>().Where(t => t.Kind != ThingKind.Start).GroupBy(t => t.Kind).OrderBy(g => g.Key)) Group("t" + g.Key, ThingTitle(g.Key), g, Theme.White); Group("s9", L("Places for versus rules"), l.Where(i => i is PlaceObj p && PlaceNames.Find(p.P.Name, out _, out _)), Theme.C(0xC8C8C8));
    }

    void MissionPanel()
    {
        var d = Doc!; var m = d.Mission!; W.Head(L("Soldiers")); W.Label(L("{0} of {1}", d.All<GuardObj>().Count(), MaxSoldiers), d.All<GuardObj>().Count() > MaxSoldiers ? Theme.Bad : null);
        if (m.Own) W.Hint(L("The list of soldiers is yours: exactly these stand on the map.")); else { W.Hint(L("The script of the stage chooses its soldiers, some of them at random. RAXA shows one draw. Routes can be moved; to add, take away or arm soldiers make the list your own.")); if (W.Btn(L("Make the list my own"), true, -1, null, m.Kits.Count > 0)) Edit(L("Make the list my own"), () => d.Mission = m with { Own = true }); }
        if (m.Own)
        {
            if (W.Btn(L("New soldier: click where he stands"), true, -1, null, m.Kits.Count > 0 && d.All<GuardObj>().Count() < MaxSoldiers, _tool == Tool.Soldier)) UseTool(Tool.Soldier);
            W.Int(L("How many"), ref _soldiers, 1, MaxSoldiers); if (W.Btn(L("Suggest start, soldiers and routes"), false, -1, L("Spreads everything over the ground that can be walked on"))) SuggestMission();
        }
        if (m.Kits.Count == 0) W.Hint(L("This stage brings no soldiers. Choose a base stage with soldiers to use them."));
        if (m.Cases.Count > 0)
        {
            W.Head(L("Cases of the script")); W.Hint(L("A stage can serve several missions. Values of the saved game decide which one: choose them to see what the script does then."));
            foreach (var (k, v) in m.Cases.OrderByDescending(c => c.Value.Length).Take(8)) { var all = v.Append(0).Distinct().Order().ToList(); int i = Math.Max(0, all.IndexOf(d.Cases.GetValueOrDefault(k))); if (W.Combo(CaseTitle(k), ref i, all.ConvertAll(x => x.ToString()))) { int val = all[i]; ReadCases(k, val); } }
        }
        W.Head(L("How it works")); W.Hint(L("Player start and truck: choose them in the list and move them. The delivery truck brings the men that the player drags to it. Allies wait in cardboard boxes at the player start, the game sees to that itself. The goal of the mission comes from the script of the base stage: training stages end when every soldier is out, Infinity missions follow their own orders. The script window shows every line."));
    }
    const int MaxSoldiers = 20;
    static string CaseTitle(long k) => GclRun.KeyName(k) switch { "game_050" => L("Difficulty"), var n => n };

    /// <summary>Reads the stage again with another value of the saved game. What was changed stays only when nothing depends on it.</summary>
    void ReadCases(long key, int value)
    {
        var d = Doc!; void Go() { var c = new Dictionary<long, int>(d.Cases) { [key] = value }; Edit(L("Cases of the script"), () => { d.Cases = c; Mission.Again(d); }); Sel.Clear(); }
        if (d.Mission!.Own || d.All<ThingObj>().Any(t => (t.Pos - t.From).Length > 1)) Ask(L("Soldiers and things are read from the script again. Your changes to them are lost."), L("Read again"), Go); else Go();
    }

    void SuggestMission()
    {
        var d = Doc!.Freeze(); int n = _soldiers; Run(L("Looking for good places"), t => { d.Begin("x"); SoloMake.Layout(d, n, [], t); return d; }, r => { Edit(L("Suggest a layout"), () => { Doc!.Items = [.. Doc.Items.Where(i => i is not (GuardObj or RouteObj or ThingObj or PlaceObj)), .. r.Items.Where(i => i is GuardObj or RouteObj or ThingObj or PlaceObj)]; Doc.Dirty |= Part.Places | Part.Script; Doc.Renumber(); }); Sel.Clear(); Say(L("{0} soldiers with routes.", n), Grade.Good); }, true);
    }

    void PutSoldier(V3 p)
    {
        var d = Doc!; if (d.Mission is not { Kits.Count: > 0 } m) return; var kit = (Chosen.FirstOrDefault() as GuardObj) is { } c ? new Kit(c.Word, c.Unit, c.Type, c.Weapon) : m.Kits[0]; int id = 0; var look = Item.Way(Item.Wrap(Cam.Yaw + 180));
        Edit(L("New soldier"), () => { var at = new V3(Math.Round(p.X), Math.Round(p.Y), Math.Round(p.Z)); ColStop S(int act, int move, int time) => new() { Pos = at, Look = at + look * 10000 + new V3(0, 1500, 0), Act = act, Move = move, Time = time, Turn = (short)Math.Round(Math.Atan2(look.X, look.Z) * 32768 / Math.PI) }; id = SoloMake.AddSoldier(d, kit, new ColRoute { Stops = [S(0, 0, 0), S(1, 1, 300)] }).g.Id; }); Sel.Set(id);
    }
    /// <summary>Next stop of the chosen route.</summary>
    void PutStop(V3 p)
    {
        var d = Doc!; if (ChosenRoute() is not { } r) { Say(L("Choose a soldier or a route first."), Grade.Warning); return; }
        Edit(L("New stop"), () => { var q = d.Own<RouteObj>(r.Id)!; var at = new V3(Math.Round(p.X), Math.Round(p.Y), Math.Round(p.Z)); var last = q.R.Stops.Count > 0 ? q.R.Stops[^1] : new ColStop { Act = 1, Move = 1, Time = 120 }; var v = at - last.Pos; double l = Math.Max(1, Math.Sqrt(v.X * v.X + v.Z * v.Z)); var w = new V3(v.X / l, 0, v.Z / l); q.R.Stops.Add(last with { Pos = at, Look = at + w * 10000 + new V3(0, 1500, 0), Act = 1, Move = 1, Time = 120, Turn = (short)Math.Round(Math.Atan2(w.X, w.Z) * 32768 / Math.PI) }); q.At = q.R.Stops.Count - 1; });
    }
    RouteObj? ChosenRoute() => Chosen.FirstOrDefault() switch { RouteObj r => r, GuardObj g => Doc!.All<RouteObj>().FirstOrDefault(r => r.R.Name == g.Route), _ => null };

    void GuardInspector(GuardObj g, string key)
    {
        var d = Doc!; var m = d.Mission!; int id = g.Id; if (!m.Own) W.Hint(L("Chosen by the script. Make the list your own to change him.")); else
        {
            var kits = m.Kits.Select(k => new Kit(k.Word, k.Unit, k.Type, 0)).Distinct().ToList(); int i = kits.FindIndex(k => k.Word == g.Word && k.Unit == g.Unit && k.Type == g.Type); if (W.Combo(L("Body"), ref i, kits.ConvertAll(k => L("Body {0}, unit {1}", k.Type, k.Unit))) && i >= 0) { var k = kits[i]; int w = m.Kits.Find(x => x.Word == k.Word && x.Unit == k.Unit && x.Type == k.Type)!.Weapon; Edit(L("Body"), () => { var q = d.Own<GuardObj>(id)!; q.Word = k.Word; q.Unit = k.Unit; q.Type = k.Type; q.Weapon = w; }); }
            var arms = m.Kits.Where(k => k.Word == g.Word && k.Unit == g.Unit && k.Type == g.Type).Select(k => k.Weapon).Distinct().Order().ToList(); int a = arms.IndexOf(g.Weapon); if (W.Combo(L("Weapon"), ref a, arms.ConvertAll(x => L("Weapon {0}", x)), L("Weapons that stock stages give to this body")) && a >= 0) Edit(L("Weapon"), () => d.Own<GuardObj>(id)!.Weapon = arms[a]);
            int wn = g.Weapon; if (W.Int(L("Weapon number"), ref wn, 0, 30)) Edit(L("Weapon"), () => d.Own<GuardObj>(id)!.Weapon = wn, key + "w");
            var rs = d.All<RouteObj>().ToList(); int ri = rs.FindIndex(r => r.R.Name == g.Route); if (W.Combo(L("Route"), ref ri, rs.ConvertAll(r => r.Name)) && ri >= 0) Edit(L("Route"), () => { var q = d.Own<GuardObj>(id)!; q.Route = rs[ri].R.Name; q.Start = 0; Mission.Seat(q, rs[ri].R); });
        }
        if (ChosenRoute() is { } mine) RouteStops(mine, key);
    }
    void RouteInspector(RouteObj r, string key)
    {
        W.Info(L("Soldiers on it"), string.Join(", ", Doc!.All<GuardObj>().Where(g => g.Route == r.R.Name).Select(g => g.Name)) is { Length: > 0 } s ? s : L("nobody at the start")); RouteStops(r, key);
    }
    void RouteStops(RouteObj r, string key)
    {
        var d = Doc!; int id = r.Id; W.Head(L("Stops of the route")); if (W.Btn(L("New stop: click on the ground"), true, -1, null, true, _tool == Tool.Stop)) UseTool(Tool.Stop);
        for (int i = 0; i < r.R.Stops.Count; i++) { var s = r.R.Stops[i]; if (W.Line("stop" + i, $"{i + 1}.  {s.Pos.X / 1000:0.0}  {s.Pos.Y / 1000:0.0}  {s.Pos.Z / 1000:0.0}", r.At == i && Sel.Has(id), s.Time > 0 ? $"{s.Time / 60.0:0.#} s" : null, false, null, 0, 23, 0, null, true, true)) { r.At = r.At == i && Sel.Has(id) ? -1 : i; Sel.Set(id); Sel.Rev++; } if (i > 40) break; }
        if (r.At < 0 || r.At >= r.R.Stops.Count) { W.Hint(L("Choose a stop to move it alone or to set what he does there.")); return; }
        int at = r.At; var q0 = r.R.Stops[at]; void E(string what, Func<ColStop, ColStop> f, string k) => Edit(what, () => { var q = d.Own<RouteObj>(id)!; q.R.Stops[at] = f(q.R.Stops[at]); }, key + k + at); W.Head(L("Stop {0}", at + 1)); double t = q0.Time / 60.0; if (W.Num(L("He stays"), ref t, 0, 500, .1f, "%.1f s")) E(L("He stays"), s => s with { Time = (int)Math.Round(t * 60) }, "t");
        double turn = Item.Wrap(q0.Turn / 65536.0 * 360); if (W.Num(L("He looks to"), ref turn, 0, 360, .5f, "%.0f °")) E(L("Turn"), s => s with { Turn = (short)Math.Round(turn / 360 * 65536), Look = s.Pos + Item.Way(turn) * 10000 + new V3(0, 1500, 0) }, "y"); int act = q0.Act, mv = q0.Move; if (W.Int(L("What he does"), ref act, 0, 30)) E(L("What he does"), s => s with { Act = act }, "a"); if (W.Int(L("How he goes there"), ref mv, 0, 15)) E(L("How he goes there"), s => s with { Move = mv }, "m"); W.Hint(L("Numbers as in the stock stages: most stops have 1 and 1, the first one 0 and 0; 2 with 3 comes next."));
        if (W.Btn(L("Take this stop away"), false, -1, null, r.R.Stops.Count > 1)) { Edit(L("Take this stop away"), () => { var q = d.Own<RouteObj>(id)!; q.R.Stops.RemoveAt(at); q.At = -1; }); }
    }
    void ThingInspector(ThingObj t)
    {
        W.Info(L("Kind"), ThingTitle(t.Kind)); if (t.Info.Length > 0) W.Info(t.Kind == ThingKind.Pickup ? L("Item number and count") : L("Model"), t.Info); W.Hint(t.Free ? L("Its place stands as numbers in the script: move it like anything else.") : L("The script takes its place from a named place or from another file, so it cannot be moved here."));
        if (Doc!.Mission is { } m && W.Btn(L("Take it out of the script"), false, -1)) { Edit(L("Take it out of the script"), () => { Doc.Mission = m with { Gone = [.. m.Gone, .. t.Runs] }; Doc.Remove(t.Id); }); Sel.Clear(); }
    }

    // ---------------------------------------------------------------- marks in the view
    void SoloMarks(Lines l)
    {
        if (Doc?.Mission == null || !View.Places && Step != Step.Spawns) return; uint red = Lines.Rgba(Scene3D.Red), hot = Lines.Rgba(1, .55f, .2f), dim = Lines.Rgba(Scene3D.Red.X, Scene3D.Red.Y, Scene3D.Red.Z, .45f), grey = Lines.Rgba(.85f, .85f, .85f, .9f); var guards = Doc.All<GuardObj>().ToList(); var mine = ChosenRoute(); var up = Vector3.UnitY;
        foreach (var r in Doc.All<RouteObj>())
        {
            bool on = r == mine; bool used = guards.Exists(g => g.Route == r.R.Name && !g.Hidden); if (!on && (r.Hidden && !used || !used)) continue; uint c = on ? hot : dim; var s = r.R.Stops; for (int i = 0; i + 1 < s.Count; i++) { var a = s[i].Pos.F + up * 60; var b = s[i + 1].Pos.F + up * 60; if (Vector3.Distance(a, b) > 50) l.Line(a, b, c, on ? 3 : 1.6f); }
            if (on) for (int i = 0; i < s.Count; i++) { var p = s[i].Pos.F + up * 60; bool at = r.At == i && Sel.Has(r.Id); l.Circle(p, Vector3.UnitX, Vector3.UnitZ, at ? 330 : 200, hot, at ? 4 : 2.5f, 16); var v = (s[i].Look - s[i].Pos).F with { Y = 0 }; if (v.LengthSquared() > 1) l.Line(p, p + Vector3.Normalize(v) * 550, hot, 2); }
        }
        foreach (var g in guards)
        {
            if (g.Hidden) continue; bool on = Sel.Has(g.Id); uint c = on ? hot : red; float w = on ? 3.5f : 2.2f; var b = g.At.F; var f = Item.Way(g.Way).F; var s = new Vector3(f.Z, 0, -f.X); l.Circle(b + up * 30, Vector3.UnitX, Vector3.UnitZ, 350, c, w, 20); l.Circle(b + up * 1700, Vector3.UnitX, Vector3.UnitZ, 180, c, w, 14); for (int k = 0; k < 4; k++) { var q = new Vector3(MathF.Cos(k * MathF.PI / 2), 0, MathF.Sin(k * MathF.PI / 2)); l.Line(b + q * 350 + up * 30, b + q * 180 + up * 1700, c, w * .7f); }
            var e = b + up * 1600; l.Tri(e, e + f * 3500 - s * 1400, e + f * 3500 + s * 1400, on ? Lines.Rgba(1, .55f, .2f, .22f) : Lines.Rgba(Scene3D.Red.X, Scene3D.Red.Y, Scene3D.Red.Z, .14f)); l.Loop([e, e + f * 3500 - s * 1400, e + f * 3500 + s * 1400], c, w * .5f);
        }
        foreach (var t in Doc.All<ThingObj>())
        {
            if (t.Hidden) continue; bool on = Sel.Has(t.Id); var (h, col) = t.Kind switch { ThingKind.Start => (new Vector3(350, 900, 350), Lines.Rgba(Scene3D.Neutral)), ThingKind.Truck => (new Vector3(1300, 1400, 3400), Lines.Rgba(Scene3D.Blue)), ThingKind.Pickup => (new Vector3(250, 250, 250), Lines.Rgba(Scene3D.Rung)), _ => (new Vector3(400, 600, 400), grey) }; uint c = on ? hot : col; l.Box(t.Pos.F + up * h.Y, h, (float)t.Way, c, 0, on ? 3 : 1.6f); if (t.Turns) { var f = Item.Way(t.Way).F; l.Line(t.Pos.F + up * 60, t.Pos.F + up * 60 + f * (h.Z + 700), c, on ? 3 : 2); }
        }
    }
}
