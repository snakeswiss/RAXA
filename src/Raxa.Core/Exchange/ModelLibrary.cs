// SPDX-License-Identifier: GPL-2.0-or-later
using System.Runtime.InteropServices;
using Silk.NET.Assimp;
using Silk.NET.Core.Contexts;

namespace Raxa.Core.Exchange;

/// <summary>Finds the Assimp library beside the program, in a single file build or in a developer build.</summary>
static class ModelLibrary
{
    static readonly Lazy<Assimp> One = new(Open);
    public static Assimp Api => One.Value;

    static Assimp Open()
    {
        string[] names = OperatingSystem.IsWindows() ? ["Assimp64.dll"] : OperatingSystem.IsMacOS() ? ["libassimp.6.dylib", "libassimp.5.dylib"] : ["libassimp.so.6", "libassimp.so.5"];
        var dirs = new List<string> { AppContext.BaseDirectory, Path.Combine(AppContext.BaseDirectory, "runtimes", RuntimeInformation.RuntimeIdentifier, "native") };
        dirs.Add(Path.Combine(AppContext.BaseDirectory, "runtimes", (OperatingSystem.IsWindows() ? "win-" : OperatingSystem.IsMacOS() ? "osx-" : "linux-") + RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant(), "native"));
        if (AppContext.GetData("NATIVE_DLL_SEARCH_DIRECTORIES") is string s) dirs.AddRange(s.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));
        foreach (var n in names) foreach (var d in dirs) { var p = Path.Combine(d, n); if (System.IO.File.Exists(p) && NativeLibrary.TryLoad(p, out var h)) return new Assimp(new LamdaNativeContext(x => NativeLibrary.TryGetExport(h, x, out var a) ? a : 0)); }
        foreach (var n in names) if (NativeLibrary.TryLoad(n, out var h)) return new Assimp(new LamdaNativeContext(x => NativeLibrary.TryGetExport(h, x, out var a) ? a : 0));
        throw new FormatException("the model library (Assimp) is missing: unpack the whole RAXA archive again");
    }
}
