using System.Text.RegularExpressions;

namespace Frappe.ArchitectureTests;

/// <summary>Keeps the documentation true: every link, recipe and generator it names exists.</summary>
public sealed partial class DocumentationTests
{
    private static readonly string[] Documents =
    [
        Path.Combine(Source.Root, "AGENTS.md"),
        Path.Combine(Source.Root, "README.md"),
        // The changelog quotes what a title said when it was merged; it does not have to stay true.
        .. Source
            .Files(Path.Combine(Source.Root, "docs"), "*.md")
            .Where(file => Path.GetFileName(file) is not "CHANGELOG.md"),
    ];

    [Test]
    public async Task EveryLink_LeadsToAFile()
    {
        var links = Documents
            .SelectMany(file =>
                Link().Matches(File.ReadAllText(file)).Select(link => (file, To: link.Groups["to"].Value))
            )
            .Where(link => !link.To.StartsWith("http", StringComparison.Ordinal))
            .ToList();

        var broken = links.Where(link => !Exists(Path.Combine(Path.GetDirectoryName(link.file)!, link.To)));

        await Assert.That(links.Count).IsGreaterThan(20);
        await Assert.That(broken.Select(link => $"{link.file}: {link.To}").ToArray()).IsEmpty();
    }

    [Test]
    public async Task EveryRecipeOfJust_Exists()
    {
        var recipes = Recipe()
            .Matches(await File.ReadAllTextAsync(Path.Combine(Source.Root, "justfile")))
            .Select(recipe => recipe.Groups["name"].Value)
            .ToHashSet(StringComparer.Ordinal);

        var missing = Named(Just()).Where(named => !recipes.Contains(named.Name));

        await Assert.That(missing.Select(named => $"{named.File}: just {named.Name}").ToArray()).IsEmpty();
    }

    [Test]
    public async Task EveryGenerator_Exists_AndHasARecipe()
    {
        var code = await File.ReadAllTextAsync(
            Path.Combine(Source.Root, "src", "Tools", "Frappe.Cli", "Scaffolding", "NewCommand.cs")
        );
        var generators = Generator().Matches(code).Select(generator => generator.Groups["name"].Value).ToArray();

        await Assert.That(generators.Length).IsGreaterThan(6);
        await Assert
            .That(Named(New()).Select(named => named.Name).Distinct(StringComparer.Ordinal))
            .IsEquivalentTo(generators);
    }

    [Test]
    public async Task EveryPageOfTheDocumentation_IsInItsIndex()
    {
        var folder = Path.Combine(Source.Root, "docs");
        var index = await File.ReadAllTextAsync(Path.Combine(folder, "README.md"));

        var lost = Source
            .Files(folder, "*.md")
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'))
            .Where(page => page is not "README.md" && !index.Contains($"({page})", StringComparison.Ordinal));

        await Assert.That(lost.ToArray()).IsEmpty();
    }

    [Test]
    public async Task ClaudeFile_OnlyImportsTheRulesForEveryAgent() =>
        await Assert
            .That((await File.ReadAllTextAsync(Path.Combine(Source.Root, "CLAUDE.md"))).Trim())
            .IsEqualTo("@AGENTS.md");

    private static IEnumerable<(string File, string Name)> Named(Regex pattern) =>
        Documents.SelectMany(file =>
            pattern
                .Matches(File.ReadAllText(file))
                .Select(match => (Path.GetRelativePath(Source.Root, file), match.Groups["name"].Value))
        );

    private static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    [GeneratedRegex(@"\]\((?<to>[^)#]+)\)", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Link();

    [GeneratedRegex(
        @"^(?<name>[a-z][a-z-]*)[^:\n]*:(?!=)",
        RegexOptions.CultureInvariant | RegexOptions.Multiline,
        1000
    )]
    private static partial Regex Recipe();

    [GeneratedRegex(@"(?:`|^)just (?<name>[a-z][a-z-]*)", RegexOptions.CultureInvariant | RegexOptions.Multiline, 1000)]
    private static partial Regex Just();

    [GeneratedRegex(@"(?:`|^)just new (?<name>[a-z]+)", RegexOptions.CultureInvariant | RegexOptions.Multiline, 1000)]
    private static partial Regex New();

    [GeneratedRegex(
        "new\\(\\s*\"(?<name>[a-z]+)\",\\s*\"(?:Creates (?!code)|Publishes|Runs|Gives)",
        RegexOptions.CultureInvariant,
        1000
    )]
    private static partial Regex Generator();
}
