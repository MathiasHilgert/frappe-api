using System.Text.RegularExpressions;

namespace Frappe.ArchitectureTests;

/// <summary>Keeps <c>docs/proofs.md</c> true: every proof it names exists.</summary>
public sealed partial class ProofTests
{
    private static readonly Lazy<Dictionary<string, HashSet<string>>> _tests = new(Tests);
    private static readonly Lazy<string> _rules = new(Rules);

    [Test]
    public async Task EveryNamedProof_Exists()
    {
        var rows = await File.ReadAllLinesAsync(Path.Combine(Source.Root, "docs", "proofs.md"));
        var proofs = rows.Where(row => row.StartsWith("| ", StringComparison.Ordinal))
            .Select(row => row.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            .Where(cells => cells is not (["Guarantee", "Proof"] or ["---", "---"]))
            .Select(cells =>
                (Guarantee: cells[0], Names: Name().Matches(cells[^1]).Select(name => name.Value).ToList())
            )
            .ToList();

        var unproven = proofs.Where(proof => proof.Names.Count == 0).Select(proof => proof.Guarantee);
        var missing = proofs.SelectMany(proof => proof.Names).Where(name => !Exists(name));

        await Assert.That(proofs.Count).IsGreaterThan(50);
        await Assert.That(unproven.ToArray()).IsEmpty();
        await Assert.That(missing.ToArray()).IsEmpty();
    }

    [Test]
    [Arguments("ProofTests", true)]
    [Arguments("ProofTests.EveryNamedProof_Exists", true)]
    [Arguments("ProofTests.SomethingElse", false)]
    [Arguments("GoneTests", false)]
    [Arguments("FRAPPE0001", true)]
    [Arguments("FRAPPE1001", true)]
    [Arguments("FRAPPE9999", false)]
    [Arguments("eng/BannedSymbols.txt", true)]
    [Arguments("eng/gone.txt", false)]
    public async Task Proof_IsFoundOnlyWhenItExists(string name, bool exists) =>
        await Assert.That(Exists(name)).IsEqualTo(exists);

    private static bool Exists(string name)
    {
        if (name.Contains('/', StringComparison.Ordinal))
            return File.Exists(Path.Combine(Source.Root, name));
        if (Rule().IsMatch(name))
            return _rules.Value.Contains(name, StringComparison.Ordinal);

        var parts = name.Split('.');
        return _tests.Value.TryGetValue(parts[0], out var methods) && (parts.Length == 1 || methods.Contains(parts[1]));
    }

    /// <summary>The methods marked as tests, by the class that holds them.</summary>
    private static Dictionary<string, HashSet<string>> Tests()
    {
        Dictionary<string, HashSet<string>> tests = new(StringComparer.Ordinal);
        foreach (var file in Source.Files(Path.Combine(Source.Root, "tests"), "*Tests.cs"))
        {
            var name = Path.GetFileNameWithoutExtension(file);
            if (!tests.TryGetValue(name, out var methods))
                tests[name] = methods = new(StringComparer.Ordinal);
            methods.UnionWith(Method().Matches(File.ReadAllText(file)).Select(match => match.Groups["name"].Value));
        }

        return tests;
    }

    /// <summary>Where diagnostics are declared or turned on: the analyzers, the build files and the editor config.</summary>
    private static string Rules()
    {
        var files = Source
            .Files(Path.Combine(Source.Root, "src", "Platform", "Frappe.Platform.Analyzers"))
            .Concat(Source.Files(Path.Combine(Source.Root, "eng"), "*.targets"))
            .Append(Path.Combine(Source.Root, ".editorconfig"));
        return string.Join('\n', files.Select(File.ReadAllText));
    }

    [GeneratedRegex("(?<=`)[^`,]+(?=`)", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Name();

    [GeneratedRegex("\\A(FRAPPE|CA)[0-9]{4}\\z", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex Rule();

    [GeneratedRegex(
        "\\[Test\\]((?!public )[\\s\\S])*?public (static )?(async )?Task (?<name>\\w+)\\(",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture,
        1000
    )]
    private static partial Regex Method();
}
