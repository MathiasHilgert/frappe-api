using System.Text;
using Frappe.Geo.Infrastructure.Persistence.Catalogue;

namespace Frappe.Geo.IntegrationTests;

/// <summary>Files a test writes: a country that exists nowhere, with levels no code has heard of.</summary>
internal sealed class MadeUpFiles(Dictionary<string, string> files) : ICatalogueFiles
{
    public IReadOnlyCollection<string> Names => files.Keys;

    public Stream Open(string name) => new MemoryStream(Encoding.UTF8.GetBytes(files[name]));
}
