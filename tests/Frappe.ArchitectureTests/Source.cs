using System.Runtime.CompilerServices;

namespace Frappe.ArchitectureTests;

/// <summary>The repository these tests were built from, for the rules that a compiled assembly cannot show.</summary>
internal static class Source
{
    public static string Root { get; } = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ThisFile())!, "..", ".."));

    /// <summary>The folder of a module, wherever modules may live.</summary>
    public static string Module(string name)
    {
        var shipped = Path.Combine(Root, "src", "Modules", name);
        return Directory.Exists(shipped) ? shipped : Path.Combine(Root, "tests", "Reference", name);
    }

    /// <summary>The C# files someone wrote below a folder.</summary>
    public static IEnumerable<string> Files(string folder, string pattern = "*.cs") =>
        Directory
            .EnumerateFiles(folder, pattern, SearchOption.AllDirectories)
            .Where(file => !Segments(file).Any(segment => segment is "bin" or "obj"));

    private static string[] Segments(string file) =>
        Path.GetRelativePath(Root, file).Split(Path.DirectorySeparatorChar);

    private static string ThisFile([CallerFilePath] string path = "") => path;
}
