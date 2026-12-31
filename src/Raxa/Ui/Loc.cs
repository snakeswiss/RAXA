// SPDX-License-Identifier: GPL-2.0-or-later
using System.Reflection;
using System.Text;
using System.Text.Json;
using Raxa.Core;

namespace Raxa.Ui;

/// <summary>Languages of the program. The English text is the key of every translation.</summary>
static class Loc
{
    public static readonly (string code, string name)[] Every = [("en", "English"), ("fr", "Français"), ("de", "Deutsch"), ("it", "Italiano"), ("es", "Español"), ("pt", "Português"), ("ru", "Русский"), ("ja", "日本語"), ("ko", "한국어"), ("zh", "中文"), ("ar", "العربية")];
    /// <summary>The languages whose texts are there.</summary>
    public static readonly (string code, string name)[] All = [.. Every.Where(l => l.code == "en" || Assembly.GetExecutingAssembly().GetManifestResourceInfo(l.code + ".json") != null)];
    public static string Code { get; private set; } = "en"; static Dictionary<string, string> _map = [];
    public static bool Rtl => Code == "ar";
    /// <summary>English texts that the current language lacks.</summary>
    public static readonly HashSet<string> Missing = [];

    public static byte[] Asset(string name) { using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name) ?? throw new FileNotFoundException(name); var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); }
    public static Dictionary<string, string> Load(string code) { try { return JsonSerializer.Deserialize<Dictionary<string, string>>(Asset(code + ".json")) ?? []; } catch (FileNotFoundException) { return []; } }

    public static void Set(string code)
    {
        if (!All.Any(a => a.code == code)) code = "en"; Code = code; _map = code == "en" ? [] : Load(code); Missing.Clear(); Tr.Map = s => { if (Code == "en") return s; if (_map.TryGetValue(s, out var t)) return t; Missing.Add(s); return s; };
    }
    /// <summary>Every character that the texts of this language use.</summary>
    public static IEnumerable<char> Letters() => _map.Values.SelectMany(v => v).Concat(All.SelectMany(a => a.name)).Distinct();
    /// <summary>Language of the computer when the program has it.</summary>
    public static string System()
    {
        var l = Environment.GetEnvironmentVariable("LANG") ?? ""; if (OperatingSystem.IsWindows()) try { l = Windows(); } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { } foreach (var a in All) if (l.StartsWith(a.code, StringComparison.OrdinalIgnoreCase)) return a.code; return "en";
    }
    [global::System.Runtime.InteropServices.DllImport("kernel32", CharSet = global::System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetUserDefaultLocaleName(StringBuilder s, int n);
    static string Windows() { var b = new StringBuilder(90); GetUserDefaultLocaleName(b, 90); return b.ToString(); }

    // ---------------------------------------------------------------- Arabic: joined letters, right to left
    // first presentation form of the letters from U+0621, and how many forms follow it: alone, end, start, middle
    static readonly (int at, int n)[] Forms = [(0xFE80, 1), (0xFE81, 2), (0xFE83, 2), (0xFE85, 2), (0xFE87, 2), (0xFE89, 4), (0xFE8D, 2), (0xFE8F, 4), (0xFE93, 2), (0xFE95, 4), (0xFE99, 4), (0xFE9D, 4), (0xFEA1, 4), (0xFEA5, 4), (0xFEA9, 2), (0xFEAB, 2), (0xFEAD, 2), (0xFEAF, 2), (0xFEB1, 4), (0xFEB5, 4), (0xFEB9, 4), (0xFEBD, 4), (0xFEC1, 4), (0xFEC5, 4), (0xFEC9, 4), (0xFECD, 4), (0, 0), (0, 0), (0, 0), (0, 0), (0, 0), (0x640, 5), (0xFED1, 4), (0xFED5, 4), (0xFED9, 4), (0xFEDD, 4), (0xFEE1, 4), (0xFEE5, 4), (0xFEE9, 4), (0xFEED, 2), (0xFEEF, 2), (0xFEF1, 4)];
    static (int at, int n) Form(char c) => c is >= '\u0621' and <= '\u064A' ? Forms[c - 0x621] : (0, 0);
    static bool Mark(char c) => c is >= '\u064B' and <= '\u0652';
    static bool IsArabic(char c) => c is >= '\u0600' and <= '\u06FF' or >= '\uFB50' and <= '\uFEFF';

    static string Shape(string s)
    {
        var b = new StringBuilder(); for (int i = 0; i < s.Length; i++)
        {
            char c = s[i]; var (at, n) = Form(c); if (Mark(c)) continue; if (at == 0) { b.Append(c); continue; } int p = i - 1, q = i + 1; while (p >= 0 && Mark(s[p])) p--; while (q < s.Length && Mark(s[q])) q++; bool before = p >= 0 && Form(s[p]).n >= 4, after = q < s.Length && Form(s[q]).n >= 2 && n >= 4;
            if (c == '\u0644' && q < s.Length && s[q] is '\u0622' or '\u0623' or '\u0625' or '\u0627' && c == '\u0644') { int l = s[q] switch { '\u0622' => 0xFEF5, '\u0623' => 0xFEF7, '\u0625' => 0xFEF9, _ => 0xFEFB }; b.Append((char)(l + (before ? 1 : 0))); i = q; continue; }
            if (n == 5) { b.Append(c); continue; } b.Append((char)(at + (before && after ? 3 : after ? 2 : before && n > 1 ? 1 : 0)));
        }
        return b.ToString();
    }

    /// <summary>One line as it is drawn from left to right.</summary>
    public static string Show(string s)
    {
        if (!Rtl) return s; bool any = false; foreach (char c in s) any |= IsArabic(c); if (!any) return s; int hash = s.IndexOf("##", StringComparison.Ordinal); var tail = hash >= 0 ? s[hash..] : ""; if (hash >= 0) s = s[..hash]; s = Shape(s);
        var run = new List<(bool rtl, string t)>(); int k = 0; while (k < s.Length) { bool ltr = Strong(s[k]); int e = k; if (ltr) { int last = k; while (e < s.Length && !IsArabic(s[e])) { if (Strong(s[e]) || s[e] is '%' or ')' && s[k] == '(') last = e; e++; } e = last + 1; } else while (e < s.Length && !Strong(s[e])) e++; run.Add((!ltr, s[k..e])); k = e; }
        var o = new StringBuilder(); for (int i = run.Count - 1; i >= 0; i--) { if (!run[i].rtl) { o.Append(run[i].t); continue; } var t = run[i].t; for (int j = t.Length - 1; j >= 0; j--) o.Append(t[j] switch { '(' => ')', ')' => '(', '[' => ']', ']' => '[', '<' => '>', '>' => '<', var c => c }); } return o + tail;
        static bool Strong(char c) => char.IsAsciiLetterOrDigit(c) || c is >= 'À' and < '\u0600' || c is '-' or '+' && false || c is '_' or '/' or '\\';
    }
}
