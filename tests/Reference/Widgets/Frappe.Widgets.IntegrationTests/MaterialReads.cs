using System.Collections.Concurrent;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>The tenant each caller's read of the catalogue ran in.</summary>
internal sealed class MaterialReads
{
    private readonly ConcurrentDictionary<string, TenantId?> _tenants = new(StringComparer.Ordinal);

    public void Record(string subject, TenantId? tenant) => _tenants[subject] = tenant;

    /// <summary>Whether the caller read the catalogue, and the tenant that read ran in.</summary>
    public bool TryGet(string subject, out TenantId? tenant) => _tenants.TryGetValue(subject, out tenant);
}
