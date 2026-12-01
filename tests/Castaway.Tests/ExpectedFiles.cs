using System.Runtime.CompilerServices;

namespace Castaway.Tests;

/// <summary>
/// Reads and writes the expected output files in Expected/. Set CASTAWAY_UPDATE_EXPECTED=1 to rewrite them from
/// what the generator writes now; review the diff before keeping it.
/// </summary>
internal static class ExpectedFiles
{
    public static bool Updating => Environment.GetEnvironmentVariable("CASTAWAY_UPDATE_EXPECTED") == "1";

    public static string Path(string name, [CallerFilePath] string here = "") =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(here)!, "Expected", name + ".cs");

    public static string Read(string name)
    {
        var path = Path(name);
        return File.Exists(path) ? File.ReadAllText(path).Replace("\r\n", "\n") : string.Empty;
    }

    public static void Write(string name, string text) => File.WriteAllText(Path(name), text);
}
