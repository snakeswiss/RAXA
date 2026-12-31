// SPDX-License-Identifier: GPL-2.0-or-later
namespace Raxa.Core.Scene;

/// <summary>What each single player stage of the discs can serve for: words such as ladder, men3, dog, boss:Gene.</summary>
public static class Bases
{
    static readonly Dictionary<(int, string), string[]> All = Load();
    static Dictionary<(int, string), string[]> Load() { using var r = new StreamReader(typeof(Bases).Assembly.GetManifestResourceStream("bases.txt")!); var d = new Dictionary<(int, string), string[]>(); while (r.ReadLine() is { } l) if (l.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [var g, var s, .. var w]) d[(g == "ops" ? 1 : 2, s)] = w; return d; }
    /// <summary>game: 1 = Portable Ops, 2 = Portable Ops Plus.</summary>
    public static string[] Of(int game, string stage) => All.GetValueOrDefault((game, stage)) ?? [];
    public static bool Has(int game, string stage, string word) => Of(game, stage).Contains(word);
}
