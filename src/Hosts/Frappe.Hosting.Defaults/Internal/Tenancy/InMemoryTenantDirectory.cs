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
    ) => Task.FromResult(PageOf(isActiveOnly: true, after, limit));

    public Task<IReadOnlyList<TenantId>> ListKeptAsync(
        TenantId? after,
        int limit,
        CancellationToken cancellationToken
    ) => Task.FromResult(PageOf(isActiveOnly: false, after, limit));

    public Task<bool> ExistsAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(_tenants.ContainsKey(tenantId.Value));

    public Task<bool> IsActiveAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(_tenants.TryGetValue(tenantId.Value, out var active) && active);

    private IReadOnlyList<TenantId> PageOf(bool isActiveOnly, TenantId? after, int limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        return
        [
            .. _tenants
                .Where(tenant => tenant.Value || !isActiveOnly)
                .Where(tenant => after is not { } last || tenant.Key.CompareTo(last.Value) > 0)
                .Take(limit)
                .Select(tenant => new TenantId(tenant.Key)),
        ];
    }
}
