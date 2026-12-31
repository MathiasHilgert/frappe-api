using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Resources;

namespace Frappe.ArchitectureTests;

/// <summary>What one file of texts holds, without what it would take from a more general language.</summary>
internal static class TextFile
{
    /// <summary>The texts of one language by their name; <see langword="null"/> when it has no file.</summary>
    public static Dictionary<string, string>? Read(ResourceManager file, string language) =>
        file.GetResourceSet(CultureInfo.GetCultureInfo(language), createIfNotExists: true, tryParents: false)
            ?.Cast<DictionaryEntry>()
            .ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!, StringComparer.Ordinal);

    /// <summary>The texts of a file that an assembly may lack, as if it were empty.</summary>
    public static Dictionary<string, string> ReadOrEmpty(Assembly assembly, string name, string language)
    {
        var exists = assembly.GetManifestResourceNames().Contains($"{name}.resources", StringComparer.Ordinal);
        return (exists ? Read(new ResourceManager(name, assembly), language) : null) ?? new(StringComparer.Ordinal);
    }
}
