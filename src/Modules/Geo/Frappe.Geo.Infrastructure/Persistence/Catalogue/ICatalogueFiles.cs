namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>
/// A place the reviewed files of the catalogue come from. The module ships one inside its assembly; whatever else is
/// registered adds files, which is how a country arrives without a line of code.
/// </summary>
internal interface ICatalogueFiles
{
    /// <summary>The files it holds, as paths with forward slashes: <c>countries/AR.json</c>.</summary>
    IReadOnlyCollection<string> Names { get; }

    Stream Open(string name);
}
