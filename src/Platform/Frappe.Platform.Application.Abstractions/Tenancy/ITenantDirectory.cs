namespace Frappe.Platform.Application.Abstractions.Tenancy;

/// <summary>
/// Knows which tenants exist, which are active and which the platform still keeps something of, and nothing else about them.
/// </summary>
public interface ITenantDirectory
{
    /// <summary>Lists active tenants in id order, one page at a time: the ones that work.</summary>
    /// <param name="after">The last tenant of the previous page, or <see langword="null"/> for the first page.</param>
    /// <param name="limit">The maximum number of tenants to return.</param>
    /// <param name="cancellationToken">Cancels the listing.</param>
    Task<IReadOnlyList<TenantId>> ListActiveAsync(TenantId? after, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Lists every tenant that still has data, in id order, one page at a time: the active ones and those that are closed,
    /// suspended or archived, and not the erased. It is for what the platform does with what it keeps, such as protecting
    /// it with a new key; the work of a tenant is only for the active ones.
    /// </summary>
    /// <param name="after">The last tenant of the previous page, or <see langword="null"/> for the first page.</param>
    /// <param name="limit">The maximum number of tenants to return.</param>
    /// <param name="cancellationToken">Cancels the listing.</param>
    Task<IReadOnlyList<TenantId>> ListKeptAsync(TenantId? after, int limit, CancellationToken cancellationToken);

    /// <summary>
    /// Whether it is or was a tenant, whatever happened to it. One that was erased is too: whoever runs the platform still
    /// has to look at how that goes.
    /// </summary>
    Task<bool> ExistsAsync(TenantId tenantId, CancellationToken cancellationToken);

    Task<bool> IsActiveAsync(TenantId tenantId, CancellationToken cancellationToken);
}
