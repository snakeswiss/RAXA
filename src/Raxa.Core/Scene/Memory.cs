// SPDX-License-Identifier: GPL-2.0-or-later
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>
/// Memory a stage takes on a PSP. The game keeps one heap for the stage; its size is the same on every model, a PSP-2000 or later has no more.
/// Files stay in it whole, every placed model adds an object, the level adds a drawing list. The rest was measured in the running game, stage by stage.
/// </summary>
public sealed record Memory
{
    public required int Heap { get; init; }
    public int Model { get; init; } public int Pictures { get; init; } public int Collision { get; init; } public int Script { get; init; } public int Paths { get; init; } public int Other { get; init; }
    /// <summary>Objects and copies of placed models, and the drawing list of the level.</summary>
    public int Objects { get; init; }
    /// <summary>What the game itself takes in this stage: people, sounds, menus.</summary>
    public int Game { get; init; }
    public int Soldiers { get; init; }
    /// <summary>The value for Game was measured with this base stage; otherwise it is the middle of all stages.</summary>
    public bool Measured { get; init; }
    public bool Solo { get; init; }
    public int Used => Model + Pictures + Collision + Script + Paths + Other + Objects + Game + Soldiers;
    public int Free => Heap - Used;
    /// <summary>Largest free piece: the heap has small holes.</summary>
    public int Largest => Math.Max(0, Free - (Solo ? 18_000 : 57_000));
    /// <summary>Free memory a stage needs: a match with six players and its effects, or as much as the tightest stage of the game has.</summary>
    public int Wanted => Solo ? 609_000 : 700_000;
    public int Least => Solo ? 300_000 : 532_000;
    public Grade Grade => Free < Least ? Grade.Error : Free < Wanted ? Grade.Warning : Grade.Good;

    public const int PlusVersus = 6_621_184, PlusSolo = 9_109_504, OpsVersus = 6_350_848, OpsSolo = 9_043_968, PerPlayer = 61_500, PerSoldier = 40_640, PerStrip = 158;
    static readonly Dictionary<string, int> Known = Load();
    static Dictionary<string, int> Load() { using var r = new StreamReader(typeof(Memory).Assembly.GetManifestResourceStream("memory.txt")!); var d = new Dictionary<string, int>(); while (r.ReadLine() is { } l) if (l.Split(' ') is [var g, var s, var v]) d[$"{g} {s}"] = int.Parse(v); return d; }

    /// <summary>Counts objects, copies and strips of everything the script puts on the map.</summary>
    static int Placed(Stage st, Gcx g)
    {
        var files = st.All().Where(f => f.name.EndsWith(".mdp") && Mdp.Is(f.data)).GroupBy(f => Hash.Str24(f.name[..^4])).ToDictionary(x => x.Key, x => x.First()); uint level = st.LevelName is { } n ? Hash.Str24(n[..^4]) : 0; var size = new Dictionary<uint, (int m, int s, int v)>(); var seen = new HashSet<string>(); var count = new HashSet<uint>(); int sum = 0;
        (int m, int s, int v) Size(uint h) { if (!size.TryGetValue(h, out var z)) { var m = new Mdp(files[h].data); size[h] = z = (m.Meshes.Count, m.Meshes.Sum(x => x.Strips), m.Meshes.Sum(x => x.Verts)); } return z; }
        foreach (var a in new GclRun(g).All)
        {
            if (a.Class is not (StageScript.Scenery or 0x6E568B)) continue; uint h = (a.Opt('m') ?? a.Opt('X') ?? a.Opt('E'))?.FirstOrDefault(v => v.Kind == Val.Kinds.Name).Name ?? 0; if (!files.ContainsKey(h) || !seen.Add($"{h} {string.Join(',', a.Opt('p') ?? [])}")) continue;
            var (m, s, v) = Size(h); sum += 272 + 192 * m; if (h == level) sum += PerStrip * s; if (!count.Add(h) && !(a.Opt('f') is { Count: > 0 } f && (f[0].N & 65536) != 0)) sum += 96 + 80 * m + 12 * s + 20 * v;
        }
        return sum;
    }

    /// <summary>1 = Portable Ops, 2 = Portable Ops Plus, 0 = no program module.</summary>
    public static int GameOf(Stage? s) => s?.Module is not { } m ? 0 : m.EndsWith("kai") || m.StartsWith("tr") || m.StartsWith("bossrush") ? 2 : 1;

    /// <summary>For an open map whose stage files are st: the region that takes most.</summary>
    public static Memory Of(MapDoc d, Stage st) => Of(st, GameOf(st) is var g and > 0 ? g : 2, d.Mission != null, d.Mission == null ? 0 : d.All<GuardObj>().Count() - d.Mission.Stock);

    /// <summary>Free bytes of each region: scripts and letters have different sizes.</summary>
    public IReadOnlyList<(string Region, int Free)> Regions { get; init; } = [];

    /// <summary>game: 1 = Portable Ops, 2 = Portable Ops Plus. soldiers: how many more or fewer than the base stage has.</summary>
    public static Memory Of(Stage st, int game, bool solo, int soldiers = 0)
    {
        int pics = 0, model = 0; foreach (var (n, d) in st.All()) if (n.EndsWith(".mdp") || n.EndsWith(".mdpb")) model += d.Length; else if (n.EndsWith(".txp")) pics += d.Length;
        var full = st.ForRegion(null, false); int Get(string n) => full.TryGetValue(n, out var v) ? v.Length : 0; int End(string e) => full.Where(f => f.Key.EndsWith(e)).Sum(f => f.Value.Length);
        int all = st.Dar == null && st.Qar == null ? full.Where(f => f.Key.EndsWith(".mdp") || f.Key.EndsWith(".mdpb") || f.Key.EndsWith(".txp") || f.Key.EndsWith(".lt2")).Sum(f => f.Value.Length) : Get("cache.dar") + Get("cache.qar");
        int objects = 0; foreach (var n in st.Scripts) try { objects = Placed(st, new Gcx(st.Files[n])); break; } catch (FormatException e) { System.Diagnostics.Debug.WriteLine(e.Message); }
        var tag = game == 1 ? "ops " : "plus "; bool known = Known.TryGetValue(tag + st.Module, out int rest); if (!known) rest = Known[tag + (solo ? "solo" : "versus")]; int Heap(bool eu) => game == 1 ? solo ? eu ? 9_109_504 : OpsSolo : eu ? 6_389_760 : OpsVersus : solo ? eu ? 9_240_576 : PlusSolo : eu ? 6_690_816 : PlusVersus;
        // measured with the US discs; the European ones take more for their letters, the Japanese ones a little less
        int Extra(bool eu) => !eu ? 0 : solo ? 52_000 : game == 1 ? 75_000 : 87_000;
        Memory One(string end) => new() { Heap = Heap(end == "_eu"), Solo = solo, Model = model, Pictures = pics, Other = Math.Max(0, all - model - pics) + Get("minifont.fcx" + end), Collision = End(".geom"), Paths = End(".nav") + End(".zon"), Script = Get("scenerio.gcx" + end), Objects = objects, Game = rest + Extra(end == "_eu"), Measured = known, Soldiers = soldiers * PerSoldier };
        var by = Stage.Regions.Where(r => Get("scenerio.gcx_" + r) > 0).Select(r => (r, m: One("_" + r))).ToList(); if (by.Count == 0) return One(""); return by.MinBy(x => x.m.Free).m with { Regions = by.Select(x => (x.r, x.m.Free)).ToList() };
    }
}
