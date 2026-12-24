using System.Collections;
using System.Globalization;
using System.Resources;
using System.Text;
using System.Text.RegularExpressions;

namespace Frappe.ArchitectureTests;

/// <summary>The texts of the system, in every file of every module: no language is left half written.</summary>
public sealed partial class SystemTextTests
{
    private const string Extension = ".resources";

    /// <summary>The languages the Api speaks besides English, from the most general.</summary>
    private static readonly string[] Spoken = ["es"];

    private static readonly string[] Variants = ["es-AR", "es-MX"];

    private static readonly Dictionary<string, string> Nothing = new(StringComparer.Ordinal);

    public static IEnumerable<Func<ResourceManager>> Files() =>
        PlatformAssemblies
            .ModuleApplication.Concat(PlatformAssemblies.ModulePresentation)
            .Concat(PlatformAssemblies.ModuleInfrastructure)
            .Append(PlatformAssemblies.Http)
            .SelectMany(assembly =>
                assembly
                    .GetManifestResourceNames()
                    .Where(name => name.EndsWith(Extension, StringComparison.Ordinal))
                    .Select(name => (Func<ResourceManager>)(() => new(name[..^Extension.Length], assembly)))
            );

    [Test]
    public async Task TheFiles_AreFound()
    {
        var names = Files().Select(file => file().BaseName).ToList();

        await Assert.That(names).Contains("Frappe.Platform.Http.ProblemTitles");
        await Assert.That(names).Contains("Frappe.Widgets.Application.Technicians.NameBackup.BackupNamedTexts");
    }

    [Test]
    [MethodDataSource(nameof(Files))]
    public async Task EveryLanguage_HasEveryText(ResourceManager file)
    {
        var english = Read(file, string.Empty)!;

        foreach (var language in Spoken)
            await Assert
                .That((Read(file, language)?.Keys ?? Enumerable.Empty<string>()).Order(StringComparer.Ordinal))
                .IsEquivalentTo(english.Keys.Order(StringComparer.Ordinal), StringComparer.Ordinal);
    }

    /// <summary>A variant holds only what it says in another way: the same text again would hide a later correction.</summary>
    [Test]
    [MethodDataSource(nameof(Files))]
    public async Task EveryVariant_HoldsOnlyWhatDiffersFromItsLanguage(ResourceManager file)
    {
        foreach (var variant in Variants)
        {
            var general = Read(file, variant.Split('-')[0])!;
            var repeated = (Read(file, variant) ?? Nothing).Where(text =>
                !general.TryGetValue(text.Key, out var same)
                || string.Equals(same, text.Value, StringComparison.Ordinal)
            );

            await Assert.That(repeated.Select(text => $"{variant}: {text.Key}")).IsEmpty();
        }
    }

    /// <summary>The generator writes the English of a name, and leaves the other languages marked for a person.</summary>
    [Test]
    [MethodDataSource(nameof(Files))]
    public async Task NoText_WaitsForItsTranslation(ResourceManager file)
    {
        foreach (var language in Spoken)
        {
            var pending = (Read(file, language) ?? Nothing).Where(text =>
                text.Value.StartsWith($"[{language}]", StringComparison.Ordinal)
            );

            await Assert.That(pending.Select(text => $"{file.BaseName} {language}: {text.Key}")).IsEmpty();
        }
    }

    [Test]
    [MethodDataSource(nameof(Files))]
    public async Task EveryTranslation_FillsInTheSameValues(ResourceManager file)
    {
        var english = Read(file, string.Empty)!;

        foreach (var language in Spoken.Concat(Variants))
        {
            var different = (Read(file, language) ?? Nothing).Where(text =>
                english.TryGetValue(text.Key, out var original) && !Holes(original).SetEquals(Holes(text.Value))
            );

            await Assert.That(different.Select(text => $"{language}: {text.Key}")).IsEmpty();
        }
    }

    [Test]
    public async Task Hole_IsWhatIsFilledIn_AndNotWhatIsWrittenBetweenBraces()
    {
        await Assert.That(Holes("Hi {0}, {1:N0} of {1}")).IsEquivalentTo(["{0", "{1"]);
        await Assert.That(Holes("Write {{0}}")).IsEmpty();
        await Assert.That(Holes("{{{0}}}")).IsEquivalentTo(["{0"]);
        await Assert.That(() => Holes("Hi {0")).Throws<FormatException>();
    }

    /// <summary>What <see cref="string.Format(string, object[])"/> fills in. A text it cannot read throws here too.</summary>
    private static HashSet<string> Holes(string text)
    {
        CompositeFormat.Parse(text);
        return Hole()
            .Matches(text.Replace("{{", string.Empty, StringComparison.Ordinal))
            .Select(hole => hole.Value)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static Dictionary<string, string>? Read(ResourceManager file, string language) =>
        file.GetResourceSet(CultureInfo.GetCultureInfo(language), createIfNotExists: true, tryParents: false)
            ?.Cast<DictionaryEntry>()
            .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!, StringComparer.Ordinal);

    [GeneratedRegex(@"\{[0-9]+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Hole();
}
