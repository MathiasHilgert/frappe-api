using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// Decides whether a principal satisfies a message's policy. It never looks at a specific resource, so a denial
/// never reveals whether a resource exists. The platform treats any exception as a denial.
/// </summary>
public interface IAuthorizer
{
    ValueTask<bool> IsAllowedAsync(AuthorizationRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Whether a session that is pinned to no tenant may act in the tenant its request names. A caller who is not
    /// a member is answered as if the tenant did not exist.
    /// </summary>
    ValueTask<bool> IsMemberAsync(ICurrentPrincipal principal, TenantId tenant, CancellationToken cancellationToken);
}
