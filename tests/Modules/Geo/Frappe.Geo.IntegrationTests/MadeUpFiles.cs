using System.Text;
using Frappe.Geo.Infrastructure.Persistence.Catalogue;

namespace Frappe.Geo.IntegrationTests;

/// <summary>Files a test writes: a country that exists nowhere, with levels no code has heard of.</summary>
internal sealed class MadeUpFiles(Dictionary<string, string> files) : ICatalogueFiles
{
    public IReadOnlyCollection<string> Names => files.Keys;

    public void Add(string name, string content) => files.Add(name, content);

    public void Set(string name, string content) => files[name] = content;

    public string Read(string name) => files[name];

    public Stream Open(string name) => new MemoryStream(Encoding.UTF8.GetBytes(files[name]));
}
