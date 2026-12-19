using System.Collections.Concurrent;

namespace Frappe.Geo.Infrastructure.Holidays.Official;

/// <summary>The last copy of each file and its entity tag, so an unchanged file is not downloaded again.</summary>
internal sealed class OfficialFileCache
{
    private readonly ConcurrentDictionary<string, (string Tag, byte[] Content)> _files = new(StringComparer.Ordinal);

    public bool TryGet(string path, out (string Tag, byte[] Content) copy) => _files.TryGetValue(path, out copy);

    public void Keep(string path, string tag, byte[] content) => _files[path] = (tag, content);
}
