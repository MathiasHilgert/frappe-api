using Frappe.Geo.Infrastructure.Persistence.Catalogue;

namespace Frappe.Geo.IntegrationTests;

/// <summary>What the reviewed files of Argentina say, read the way the Migrator reads them.</summary>
internal static class ArgentinaFile
{
    public static async Task<IReadOnlyList<DivisionLine>> DivisionsAsync() => (await ReadAsync()).Divisions["AR"];

    public static async Task<IReadOnlyList<LocalityLine>> LocalitiesAsync() => (await ReadAsync()).Localities["AR"];

    private static Task<CatalogueContent> ReadAsync() =>
        new CatalogueReader([new EmbeddedCatalogueFiles()]).ReadAsync(CancellationToken.None);
}
