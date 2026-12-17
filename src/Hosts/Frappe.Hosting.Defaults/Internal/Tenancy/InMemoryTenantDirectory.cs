using System.Collections.Immutable;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Hosting.Defaults.Internal.Tenancy;

/// <summary>
/// The tenants of a development machine or of a test session. The real directory belongs to the module that owns
/// tenants; its registration replaces this one.
/// </summary>
internal sealed class InMemoryTenantDirectory : ITenantDirectory
{
    private ImmutableSortedDictionary<Guid, bool> _tenants = ImmutableSortedDictionary<Guid, bool>.Empty;

    public InMemoryTenantDirectory() { }

    public InMemoryTenantDirectory(IEnumerable<Guid> tenants)
    {
        foreach (var tenant in tenants)
            Register(new TenantId(tenant));
    }

    /// <summary>Adds a tenant, or changes whether it is active.</summary>
    public void Register(TenantId tenant, bool active = true) =>
        ImmutableInterlocked.Update(ref _tenants, tenants => tenants.SetItem(tenant.Value, active));

    public Task<IReadOnlyList<TenantId>> ListActiveAsync(
        TenantId? after,
        int limit,
        CancellationToken cancellationToken
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        IReadOnlyList<TenantId> page =
        [
            .. _tenants
                .Where(tenant => tenant.Value && (after is not { } last || tenant.Key.CompareTo(last.Value) > 0))
                .Take(limit)
                .Select(tenant => new TenantId(tenant.Key)),
        ];
        return Task.FromResult(page);
    }

    public Task<bool> ExistsAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(_tenants.ContainsKey(tenantId.Value));

    public Task<bool> IsActiveAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(_tenants.TryGetValue(tenantId.Value, out var active) && active);
}
