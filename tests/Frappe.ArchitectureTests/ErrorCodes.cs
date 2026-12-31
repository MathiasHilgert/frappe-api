using System.Text.RegularExpressions;

namespace Frappe.ArchitectureTests;

/// <summary>Every error code of the platform and of each module, read from the code that declares it.</summary>
internal static partial class ErrorCodes
{
    /// <summary>The files that declare each code, by the code.</summary>
    public static IReadOnlyDictionary<string, HashSet<string>> Declared { get; } = Read();

    /// <summary>
    /// Each error made of a constant that is not named as a code: <see cref="Declared"/> does not find what it holds.
    /// </summary>
    public static IReadOnlyList<string> NamedOtherwise { get; } =
    [
        .. from file in Files()
        from Match match in Made().Matches(File.ReadAllText(file))
        let name = match.Groups["name"].Value
        where !name.EndsWith("Code", StringComparison.Ordinal)
        select $"{Path.GetRelativePath(Source.Root, file)}: {name}",
    ];

    private static Dictionary<string, HashSet<string>> Read()
    {
        Dictionary<string, HashSet<string>> declared = new(StringComparer.Ordinal);
        foreach (var file in Files())
        {
            foreach (Match match in Declaration().Matches(File.ReadAllText(file)))
            {
                var code = match.Groups["code"].Value;
                if (!declared.TryGetValue(code, out var files))
                    declared[code] = files = new(StringComparer.Ordinal);

                files.Add(Path.GetRelativePath(Source.Root, file));
            }
        }

        return declared;
    }

    private static IEnumerable<string> Files() =>
        PlatformAssemblies
            .ModuleNames.Select(Source.Module)
            .Prepend(Path.Combine(Source.Root, "src"))
            .SelectMany(root => Source.Files(root))
            .Distinct(StringComparer.Ordinal)
            .Where(file => !Path.GetRelativePath(Source.Root, file).Contains("Tests", StringComparison.Ordinal));

    [GeneratedRegex(
        """(Error\.[A-Z][A-Za-z]+\(\s*|\bnew FieldError\([^;,]+,\s*|const string [A-Za-z]*Code\s*=\s*)"(?<code>[a-z][a-z0-9_]*(\.[a-z0-9_]+)+)"\s*[,;]""",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Declaration();

    [GeneratedRegex(
        @"(\bError\.[A-Z][A-Za-z]+\(\s*|\bnew FieldError\([^;,]+,\s*)(?<name>[A-Za-z_][A-Za-z0-9_.]*)\s*,",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        matchTimeoutMilliseconds: 1000
    )]
    private static partial Regex Made();
}
