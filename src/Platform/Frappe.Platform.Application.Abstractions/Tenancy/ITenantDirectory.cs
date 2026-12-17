namespace Frappe.Platform.Application.Abstractions.Tenancy;

/// <summary>Knows which tenants exist and which are active, and nothing else about them.</summary>
public interface ITenantDirectory
{
    /// <summary>Lists active tenants in id order, one page at a time.</summary>
    /// <param name="after">The last tenant of the previous page, or <see langword="null"/> for the first page.</param>
    /// <param name="limit">The maximum number of tenants to return.</param>
    /// <param name="cancellationToken">Cancels the listing.</param>
    Task<IReadOnlyList<TenantId>> ListActiveAsync(TenantId? after, int limit, CancellationToken cancellationToken);

    Task<bool> ExistsAsync(TenantId tenantId, CancellationToken cancellationToken);

    Task<bool> IsActiveAsync(TenantId tenantId, CancellationToken cancellationToken);
}
