using System.Reflection;

namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>The files under <c>Persistence/Data</c>, which the build embeds in the assembly.</summary>
internal sealed class EmbeddedCatalogueFiles : ICatalogueFiles
{
    private const string Prefix = "geo/";

    private static readonly Assembly Assembly = typeof(EmbeddedCatalogueFiles).Assembly;

    // The build writes the folders with the separator of the machine that built it.
    private readonly Dictionary<string, string> _resources = Assembly
        .GetManifestResourceNames()
        .Where(resource => resource.StartsWith(Prefix, StringComparison.Ordinal))
        .ToDictionary(resource => resource[Prefix.Length..].Replace('\\', '/'), StringComparer.Ordinal);

    public IReadOnlyCollection<string> Names => _resources.Keys;

    public Stream Open(string name) => Assembly.GetManifestResourceStream(_resources[name])!;
}
