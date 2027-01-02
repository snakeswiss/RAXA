// SPDX-License-Identifier: GPL-2.0-or-later
using System.Numerics;
using Raxa.Core;
using Raxa.Core.Formats;
using Raxa.Core.Scene;
using Raxa.Render;
using Raxa.Ui;

namespace Raxa;

/// <summary>Bosses of the game and of the user, items with choices, Kerotans, the course of SaveMGO.</summary>
sealed partial class App
{
    Arena? _arena;

    void BossPanel(ThingObj t)
    {
        var d = Doc!; W.Info(L("Boss"), t.Info); var a = _arena ?? BossMake.ArenaOf(d); double r = a.Radius / 1000; int n = a.Stops; bool floors = a.Floors; if (t.Info != "Metal Gear" && W.Num(L("How far he goes, in metres"), ref r, 5, 60, .2f, "%.0f m")) _arena = a = a with { Radius = r * 1000 };
        if (t.Info is "Python" or "Null" && W.Int(L("Stops on his way"), ref n, 4, 100)) _arena = a = a with { Stops = n }; if (BossMake.Walks(t.Info) && W.Check(L("He uses other floors too"), ref floors)) _arena = a = a with { Floors = floors };
        if (t.Field is { } f) { double w = (f[2] - f[0]) / 1000, l = (f[3] - f[1]) / 1000; int id = t.Id; void Size(double x, double z) => Edit(L("His field"), () => { var q = d.Own<ThingObj>(id)!; double mx = (f[0] + f[2]) / 2, mz = (f[1] + f[3]) / 2; q.Field = [mx - x * 500, mz - z * 500, mx + x * 500, mz + z * 500]; d.Dirty |= Part.Script; }, "field" + id); if (W.Num(L("His field from west to east"), ref w, 2, 80, .2f, "%.0f m")) Size(w, l); if (W.Num(L("His field from north to south"), ref l, 2, 80, .2f, "%.0f m")) Size(w, l); W.Hint(L("The stock field is 26 x 30 m. He does not walk round walls: keep it free of them.")); }
        if (W.Btn(L("Make the fight here"), true, -1, L("Lays out his way, the start of the player and the things of the fight round the place where the boss stands now"))) MakeArena(a with { Middle = t.Pos }); if (W.Btn(L("Find the best ground"), false, -1, L("The most open place of the map becomes the arena"))) MakeArena(a with { Middle = null });
        if (d.All<RouteObj>().FirstOrDefault(x => x.R.Name == t.Round && x.R.Stops.Count > 0) is { } way && BossMake.Walks(t.Info) && W.Btn(L("Change his way by hand"), false, -1, L("Selects it: every stop can be moved, taken away or added"))) { Sel.Set(way.Id); return; }
        W.Hint(L("RAXA reads the collision and keeps his way on ground that can be walked on. When the map changes, make the fight again."));
    }
    void MakeArena(Arena a) { var d = Doc!.Freeze(); Run(L("Looking for good ground"), t => { d.Begin("x"); d.Mission = d.Mission! with { Arena = a }; BossMake.Layout(d, [], t); return d; }, r => { Edit(L("Ground of the boss"), () => { Doc!.Items = [.. Doc.Items.Where(i => i is not (RouteObj or ThingObj or PlaceObj)), .. r.Items.Where(i => i is RouteObj or ThingObj or PlaceObj)]; Doc.Mission = Doc.Mission! with { Arena = r.Mission!.Arena }; Doc.Dirty |= Part.Places | Part.Script | Part.Collision; Doc.Renumber(); }); _arena = null; Sel.Clear(); if (BossMake.Of(Doc!) is { } b) Sel.Set(b.Id); Say(L("The fight is laid out."), Grade.Good); }, true); }

    void StarPanel(GuardObj g)
    {
        var d = Doc!; if (GameOf(d.Base) != 2) return; int id = g.Id; W.Head(L("Boss")); bool on = g.Star != null; if (W.Check(L("He is the boss of this stage"), ref on, L("A name, a bar for life and one for stamina"))) { if (on && d.All<GuardObj>().Count(x => x.Star != null) >= 3) { Say(L("There is room for three of these bars."), Grade.Warning); return; } Edit(L("Boss"), () => Stars.Make(d, d.Own<GuardObj>(id)!, on ? new() { Name = "OCELOT", Body = "ocelot" } : null)); return; }
        if (g.Star is not { } s) return; void Set(Star to, string key) => Edit(L("Boss"), () => Stars.Make(d, d.Own<GuardObj>(id)!, to), key + id);
        var name = s.Name; if (W.Text(L("Name"), ref name, 16)) Set(s with { Name = Course.Title(name) }, "starname"); int life = s.Life, st = s.Stamina; if (W.Int(L("Life"), ref life, 100, 99999, 100)) Set(s with { Life = life }, "starlife"); if (W.Int(L("Stamina"), ref st, 100, 99999, 100)) Set(s with { Stamina = st }, "starst");
        var bodies = Stars.All.Select(b => b.Key).Prepend("").ToList(); int i = Math.Max(0, bodies.IndexOf(s.Body)); if (W.Combo(L("Body"), ref i, [L("As the soldier"), .. Stars.All.Select(b => b.Name)], L("Ocelot carries the revolver. Everybody of the same unit looks like him: give the others another unit."))) Set(s with { Body = bodies[i] }, "starbody");
        W.Hint(L("Bars, voices and his own way of fighting come from the plugin of SaveMGO, mode CUSTOM SAVEMGO. In the missions of the game he is a soldier with this body.")); var kit = d.Mission!.Kit; W.Info(L("Voices and motions"), kit.Length > 0 ? System.IO.Path.GetFileName(kit.TrimEnd('/', '\\')) : L("none"), null, .5f);
        if (W.Btn(L("Take them from a stage of mine ..."), false, -1, L("A stage folder with boss_en.voice, boss_ja.voice and the motions that you made for your boss"))) Pick(L("Choose a stage folder"), Need.Folder, p => Edit(L("Voices and motions"), () => d.Mission = d.Mission! with { Kit = p }), "", null, true);
    }

    void LootPanel(ThingObj t)
    {
        var d = Doc!; int id = t.Id; W.Hint(t.Kind == ThingKind.Kerotan ? L("When he is shot he breaks and leaves an item. With several choices the game draws one each time the stage begins.") : L("It lies here. With several choices the game draws one each time the stage begins.")); var all = Good.All.Where(g => !g.PlusOnly || GameOf(d.Base) == 2).ToList(); var names = all.Select(g => g.Count > 1 ? $"{g.Name}  x {g.Count}" : g.Name).Prepend(L("nothing")).ToList();
        void Put(List<int> l) => Edit(L("Item"), () => d.Own<ThingObj>(id)!.Loot = l); for (int k = 0; k < t.Loot.Count; k++) { int c = k, i = all.FindIndex(g => g.Code == t.Loot[c]) + 1; if (W.Combo(t.Loot.Count == 1 ? L("Item") : L("Choice {0}", k + 1), ref i, names)) { var l = t.Loot.ToList(); l[c] = i == 0 ? 0 : all[i - 1].Code; Put(l); } }
        if (t.Loot.Count < Mission.MostChoices && W.Btn(L("One more choice"), false, -1)) Put([.. t.Loot, t.Loot.Count > 0 ? t.Loot[^1] : 3]); if (t.Loot.Count > 1 && W.Btn(L("Take the last choice away"), false, -1)) Put(t.Loot[..^1]);
        int guns = d.All<ThingObj>().SelectMany(x => x.Loot).Where(x => x >= 0x200).Distinct().Count(); if (guns > 6) W.Hint(L("{0} different weapons lie on this map: each one takes memory.", guns));
    }

    /// <summary>Folder of the player's course.</summary>
    void CourseRows(Exporter.Options o)
    {
        if (Doc!.Mission == null || GameOf(Doc.Base) != 2) return; W.Head(L("CUSTOM SAVEMGO")); bool on = o.Course > 0; if (W.Check(L("A stage of the player's own course"), ref on, L("The plugin of SaveMGO plays the folders stage01 to stage25 one after the other"))) o.Course = on ? 1 : 0; if (o.Course == 0) return;
        int n = o.Course; if (W.Int(L("Number of the stage"), ref n, 1, Course.Most, .05f)) o.Course = n; if (o.CourseTitle.Length == 0) o.CourseTitle = Course.Title(Doc.Title); if (W.Text(L("Title on the map"), ref o.CourseTitle, 30)) o.CourseTitle = Course.Title(o.CourseTitle); W.Hint(L("Copy the folder \"single player stage\" into the files folder of the plugin. Goal 1 leads to the next stage, goal 2 back to the one before."));
    }

    /// <summary>The field of the walking machine, on the ground.</summary>
    void FieldMarks(Lines l) { foreach (var t in Doc!.All<ThingObj>()) if (t.Field is { } f && !t.Hidden) { float y = (float)t.Pos.Y - 940; uint c = Sel.Has(t.Id) ? Lines.Rgba(1, .55f, .2f) : Lines.Rgba(Scene3D.Red); l.Loop([new((float)f[0], y, (float)f[1]), new((float)f[2], y, (float)f[1]), new((float)f[2], y, (float)f[3]), new((float)f[0], y, (float)f[3])], c, 2.4f); } }
}
