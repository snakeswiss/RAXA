// SPDX-License-Identifier: GPL-2.0-or-later
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Raxa.Tests;

/// <summary>Every text of the program is there in every language.</summary>
public partial class TextTests
{
    static string Root([CallerFilePath] string p = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(p)!, "..", "..")); static readonly string[] Langs = [.. new[] { "fr", "de", "it", "es", "pt", "ru", "ja", "ko", "zh", "ar" }.Where(l => File.Exists(Path.Combine(Root(), "src", "Raxa", "Assets", "lang", l + ".json")))];
    static IEnumerable<string> Sources() => Directory.EnumerateFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));
    [GeneratedRegex("""(?:(?:\bL|\bT|MapError|GeomException)\(\s*|//\s*text:\s*)("(?:[^"\\]|\\.)*")""")] private static partial Regex Call();
    static readonly HashSet<string> Texts = Sources().SelectMany(f => Call().Matches(File.ReadAllText(f)).Select(m => JsonSerializer.Deserialize<string>(m.Groups[1].Value)!)).ToHashSet();
    static Dictionary<string, string> Map(string l) => JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(Root(), "src", "Raxa", "Assets", "lang", l + ".json")))!;
    public static TheoryData<string> All => new(Langs.Append("en"));

    [Theory]
    [MemberData(nameof(All))]
    public void Complete(string l)
    {
        if (l == "en") return; var m = Map(l); Assert.Empty(Texts.Where(t => !m.ContainsKey(t))); Assert.Empty(m.Keys.Where(k => !Texts.Contains(k))); Assert.Empty(m.Where(e => string.IsNullOrWhiteSpace(e.Value)).Select(e => e.Key)); static string Holes(string s) => string.Join("", Regex.Matches(s, @"\{\d\}").Select(x => x.Value).Order()); Assert.Empty(m.Where(e => Holes(e.Key) != Holes(e.Value)).Select(e => e.Key));
    }

    [Fact]
    public void NoLongDashes() { foreach (var f in Sources().Concat(Langs.Select(l => Path.Combine(Root(), "src", "Raxa", "Assets", "lang", l + ".json")))) Assert.False(File.ReadAllText(f).Contains('\u2014') || File.ReadAllText(f).Contains('\u2013'), f); }
}
