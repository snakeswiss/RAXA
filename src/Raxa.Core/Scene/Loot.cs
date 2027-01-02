// SPDX-License-Identifier: GPL-2.0-or-later
using System.Globalization;
using Raxa.Core.Formats;

namespace Raxa.Core.Scene;

/// <summary>What can lie on a map: number, name as the game writes it, how many, the two models the game shows for it. Weapons count from 0x200.</summary>
public sealed record Good(int Code, string Name, int Count, uint Shape, uint Shadow)
{
    const uint Gun = 0x37A7BF, Box = 0xEBC35D, Food = 0xDADAE6, Rare = 0x47DC86;
    static Good W(int id, string n, int c) => new(0x200 | id, n, c, Gun, 0x2AAC23); static Good I(int id, string n, int c) => new(id, n, c, Box, 0x2AAC22); static Good F(int id, string n, int c) => new(id, n, c, Food, 0xB44A0B); static Good R(int id, string n) => new(id, n, 1, Rare, 0x0FBA8C);
    /// <summary>With the numbers and amounts of the stock stages.</summary>
    public static readonly IReadOnlyList<Good> All =
    [
        F(1, "MEDICAL KIT (S)", 3), F(2, "MEDICAL KIT (L)", 1), F(3, "RATION (S)", 3), F(4, "RATION (L)", 1), F(5, "PENTAZEMIN", 1),
        I(6, "BINOCULARS", 1), I(7, "THERM G", 200), I(8, "NVG", 200), I(9, "MINE D", 200), I(10, "BODY ARMOR", 1), I(11, "C BOX", 1), I(20, "STEALTH", 50),
        W(21, "GRENADE", 5), W(22, "STUN G", 5), W(23, "CHAFF G", 5), W(24, "SMOKE G", 5), W(26, "TNT", 5), W(28, "CLAYMORE", 5), W(29, "MAGAZINE", 5), W(31, "GA-KO", 5), W(30, "SHIELD", 30),
        W(1, "KNIFE", 1), W(2, "SP KNIFE", 5), W(3, "MK22", 8), W(4, "M1911A1", 21), W(5, "SAA", 18), W(6, "SCORPION", 90), W(7, "UZI", 96), W(17, "M10", 90), W(8, "M16A1", 60), W(9, "XM177E2", 60), W(10, "AK-47", 90), W(33, "FAMAS", 90), W(34, "M4A1", 90), W(35, "AKS74-U", 90), W(37, "P90", 150), W(11, "M37", 12), W(12, "M870", 21), W(13, "M63", 300), W(14, "SVD", 30), W(15, "MOSIN N", 15), W(16, "RPG-7", 10),
        I(27, "AMMO (9MM T)", 100), I(28, "AMMO (9MM)", 300), I(29, "AMMO (.32ACP)", 300), I(30, "AMMO (.45LC)", 100), I(31, "AMMO (.45ACP)", 100), I(32, "AMMO (5.56MM)", 300), I(33, "AMMO (7.62X39MM)", 400), I(34, "AMMO (7.62X54R)", 100), I(35, "AMMO (7.62MM T)", 50), I(36, "AMMO (12GAUGE)", 50), I(37, "AMMO (HEAT)", 20), I(38, "AMMO (5.45X39MM)", 100), I(39, "AMMO (5.7X28MM)", 300),
        R(53, "BATTERY"), R(54, "FULTON"), R(17, "SECRET DOC"), R(40, "HEART OF J"), R(41, "FASHION MAG"), R(42, "TEXTBOOK"),
    ];
    public bool Weapon => Code >= 0x200;
    public int Id => Code & 0xFF;
    /// <summary>The first game has none of these.</summary>
    public bool PlusOnly => Code is 0x221 or 0x222 or 0x223 or 0x225 or >= 38 and < 0x200;
    public static Good? Of(int code) => All.FirstOrDefault(g => g.Code == code);
}

/// <summary>Items that lie on the map or fall out of a Kerotan. Each has a list of what it can be; the game draws one of them every time the stage starts.</summary>
public static partial class Mission
{
    public const int MostChoices = 6;
    const uint LootWord = 0x52D000, FrogWord = 0x52D001, DropWord = 0x52D002; static readonly uint Frog = Hash.Str24("kerotan");
    public static bool IsLoot(ThingKind k) => k is ThingKind.Loot or ThingKind.Kerotan;

    /// <summary>The single player scripts lay out their own items with this command.</summary>
    public static bool CanLoot(Gcx g) => g.Blocks().Any(b => b.Exists(t => Makes(t, c => c == PickupClass)));
    static bool Is(Tok t, uint word) => t.Kind == 0xD && t.Hash == word;
    static bool Made(Tok t, uint cls, uint word) => Makes(t, c => c == cls) && t.Args.Count > 1 && Is(t.Args[1], word);
    static bool IsFrog(Tok t) => Made(t, CrateClass, FrogWord);
    /// <summary>Everything in a statement, also what stands in its blocks.</summary>
    static IEnumerable<Tok> Inside(Tok t) => t.Args.Concat(t.Opts.SelectMany(o => o.Args)).SelectMany(Inside).Prepend(t);
    /// <summary>One of our drawn items: a switch over its choices that holds nothing else, or the one line.</summary>
    static bool IsLoot(Tok t, uint word) => Made(t, PickupClass, word) || t.Kind == 0x60 && t.Cmd == Gcl.Switch && Inside(t).ToList() is var l && l.Exists(x => Made(x, PickupClass, word)) && l.TrueForAll(x => x.Kind != 0x70 && (!Makes(x, _ => true) || Made(x, PickupClass, word)));
    static List<double> Nums(Tok t, char o) => t.Opt(o)?.Args.Where(x => x.Kind != 0).Select(x => (double)(x.Num ?? 0)).ToList() ?? [];

    public static void ReadLoot(MapDoc d, Gcx g)
    {
        if (!CanLoot(g) || d.Mission is not { } m) return; foreach (var k in new[] { ThingKind.Loot, ThingKind.Kerotan }) m.Gears.Add(new(k, k == ThingKind.Loot ? PickupClass : CrateClass, 0, false, "")); int a = 0, b = 0; var seen = new HashSet<(uint, uint)>();
        static List<int> Choices(Tok t, uint word) { var all = Inside(t).ToList(); var l = all.Where(x => Made(x, PickupClass, word)).Select(x => (int)(Nums(x, 'i').FirstOrDefault() + 256 * Nums(x, 'f').FirstOrDefault())).ToList(); int n = all.Find(x => x.Kind == 0x60 && x.Cmd == Gcl.Switch)?.Opts.Count(o => o.Kind == 0x50 && o.Raw.Length > 0 && o.Raw[0] == 'c') ?? 1; while (l.Count < Math.Min(n, MostChoices)) l.Add(0); return l; }
        foreach (var t in g.Blocks().SelectMany(x => x).ToList())
        {
            // the same line stands in every layout that the script can draw
            if (IsFrog(t)) { if (Nums(t, 'p') is { Count: > 2 } p && seen.Add((FrogWord, t.Args[1].Raw[4]))) d.Load(New(ThingKind.Kerotan, ++b, new(p[0], p[1], p[2]), t.Opt('x')?.Args.FirstOrDefault(x => x.Kind == 8) is { } then && g.Body.Find(x => g.ProcOf(x) == (then.Raw[1] | then.Raw[2] << 8)) is { } drop ? Choices(drop, DropWord) : [])); }
            else if (IsLoot(t, LootWord) && Inside(t).First(x => Made(x, PickupClass, LootWord)) is var one && Nums(one, 'p') is { Count: > 2 } q && seen.Add((LootWord, one.Args[1].Raw[4]))) d.Load(New(ThingKind.Loot, ++a, new(q[0], q[1] - LootUp, q[2]), Choices(t, LootWord)));
        }
    }
    const int LootUp = 500;
    static ThingObj New(ThingKind k, int no, V3 at, List<int> loot) => new() { Kind = k, Word = k == ThingKind.Kerotan ? Frog : 0, No = no, Pos = at, From = at, Free = true, Loot = loot, Name = Title(k) + " " + no };
    public static ThingObj AddLoot(MapDoc d, ThingKind k, V3 at, List<int> loot) { var same = d.All<ThingObj>().Where(t => t.Kind == k).ToList(); int no = 1; while (same.Any(t => t.No == no)) no++; return d.Add(New(k, no, at, loot)); }

    static void WriteLoot(Gcx g, MapDoc d, List<Tok> homes, List<string> notes)
    {
        var l = d.All<ThingObj>().Where(t => IsLoot(t.Kind) && t.Loot.Count > 0).OrderBy(t => t.Kind).ThenBy(t => t.No).ToList(); foreach (var b in g.Blocks().ToList()) b.RemoveAll(t => IsFrog(t) || IsLoot(t, LootWord)); var left = new Queue<Tok>(g.Body.Where(b => g.ProcOf(b) > 0 && b.Args.Count > 0 && IsLoot(b.Args[0], DropWord))); foreach (var b in left) b.Args = [Tok.End]; if (l.Count == 0) return;
        if (!CanLoot(g)) { notes.Add(Tr.T("This base stage has no items: none were made.")); return; }
        string N(double v) => Math.Round(v).ToString(CultureInfo.InvariantCulture); int No(ThingObj t) => t.No / 10 * 16 + t.No % 10; var light = d.Base?.LightName is { } ln ? Hash.Str24(ln[..^4]) : 0; var text = new System.Text.StringBuilder(); int none = g.Body.Where(b => g.ProcOf(b) > 0 && b.Args.TrueForAll(x => x.Kind == 0)).Select(g.ProcOf).DefaultIfEmpty(0).Min();
        if (none == 0) none = g.AddProc(new Tok { Kind = 0x80, Args = [Tok.End] });
        string Draw(ThingObj t, uint word)
        {
            string One(int code) => Good.Of(code) is not { } o ? "" : $"chara h{PickupClass:x6} h{word:x6}:{No(t)} -k h{o.Shape:x6} -s h{o.Shadow:x6} -p {N(t.Pos.X)} {N(t.Pos.Y + LootUp)} {N(t.Pos.Z)} -h 250 -f {o.Code >> 8} -i {o.Id} -n {o.Count} -b 2 -a 0 -e @{none}\n"; var c = t.Loot.Take(MostChoices).ToList();
            return c.Count == 1 ? One(c[0]) : $"switch ({{\n command 'rand' {c.Count}\n}}) {{\n{string.Concat(c.Select((x, i) => $"case {i} {{\n{One(x)}}}\n"))}}}\n";
        }
        int Routine(string lines) { List<Tok> body = [.. Gcl.Parse(lines).Where(x => x.Kind != 0), Tok.End]; if (!left.TryDequeue(out var old)) return g.AddProc(new Tok { Kind = 0x80, Args = body }); old.Args = body; return g.ProcOf(old); }
        foreach (var t in l) text.Append(t.Kind == ThingKind.Loot ? Draw(t, LootWord) : $"chara h{CrateClass:x6} h{FrogWord:x6}:{No(t)} -E h{Frog:x6} -p {N(t.Pos.X)} {N(t.Pos.Y)} {N(t.Pos.Z)} -r 0 {N(t.Way)} 0 -l h{light:x6} -b 1 -B -200 0 -200 200 450 200 -T 28 -W 1 1 1 -f 33555714 -x @{Routine(Draw(t, DropWord))}\n");
        Insert(g, homes, Gcl.Parse(text.ToString()).Where(t => t.Kind != 0).ToList()); Arsenal.Load(g, null, l.SelectMany(t => t.Loot).Select(Good.Of).OfType<Good>().Where(x => x.Weapon).Select(x => x.Id)); notes.Add(Tr.T("{0} items and Kerotans", l.Count));
    }

    /// <summary>Lines that make things belong where the soldiers are made, beside the boss where there are none.</summary>
    static void Insert(Gcx g, List<Tok> homes, List<Tok> l)
    {
        if (homes.Count > 0) { foreach (var to in homes) { int i = to.Args.Count; while (i > 0 && to.Args[i - 1].Kind == 0) i--; to.Args.InsertRange(i, l.ConvertAll(x => x.Clone())); } return; }
        if (g.Blocks().FirstOrDefault(b => b.Exists(t => Makes(t, Bosses.ContainsKey))) is { } ring) { ring.InsertRange(ring.FindIndex(t => Makes(t, Bosses.ContainsKey)), l); return; }
        // every layout that the script can draw stands in a block of its own
        var run = new GclRun(g).All.Where(a => a.Class == UnitClass && a.Opt('u') is { Count: > 0 } u && u[0].Kind == Val.Kinds.Proc).ToList(); var makers = run.SelectMany(a => a.Path.Where(x => x.Call.Kind == 0x70 && x.Args.Exists(v => v.Kind == Val.Kinds.Proc && v.N == a.Opt('u')![0].N))).Select(x => x.Call.Call).ToHashSet(); bool any = false;
        foreach (var b in g.Blocks().ToList()) if (b.FindIndex(t => t.Kind == 0x70 && makers.Contains(t.Call) && t.Args.Exists(x => x.Kind == 8)) is >= 0 and var at) { b.InsertRange(at, l.ConvertAll(x => x.Clone())); any = true; }
        if (!any) Effects.AfterPlayers(g, l);
    }
}
