namespace Frappe.Geo.Infrastructure.Persistence.Catalogue;

/// <summary>A reviewed file says something the catalogue cannot hold. Nothing is loaded: the Migrator stops.</summary>
internal sealed class CatalogueFileException : InvalidOperationException
{
    public CatalogueFileException() { }

    public CatalogueFileException(string message)
        : base(message) { }

    public CatalogueFileException(string message, Exception innerException)
        : base(message, innerException) { }

    public CatalogueFileException(string file, string problem)
        : base($"{file}: {problem}") { }
}
