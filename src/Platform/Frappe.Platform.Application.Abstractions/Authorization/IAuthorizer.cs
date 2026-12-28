using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// Who belongs to a tenant and what they may do there. The module that keeps the members implements it. The platform
/// treats any exception as a denial.
/// </summary>
public interface IAuthorizer
{
    /// <summary>
    /// What a person is in the tenant their request names, or <see langword="null"/> when they are no member: they are
    /// answered as if the tenant did not exist. It is asked once for each request, before its unit of work opens, and what
    /// it answers goes with the principal. It is read each time and never cached, so an access that ends, ends at once.
    /// </summary>
    ValueTask<Membership?> FindMembershipAsync(
        ICurrentPrincipal principal,
        TenantId tenant,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Whether a principal satisfies a message's policy, by what the request already carries: it reads nothing. It never
    /// looks at a specific resource, so a denial never reveals whether one exists.
    /// </summary>
    bool IsAllowed(AuthorizationRequest request);
}
