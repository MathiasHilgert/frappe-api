using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Testing;

/// <summary>Grants exactly the permissions and memberships the test gave its principal.</summary>
internal sealed class TestAuthorizer : IAuthorizer
{
    public ValueTask<Membership?> FindMembershipAsync(
        ICurrentPrincipal principal,
        TenantId tenant,
        CancellationToken cancellationToken
    ) =>
        ValueTask.FromResult<Membership?>(
            principal is TestPrincipal known && (known.TenantId == tenant || known.Memberships.Contains(tenant))
                ? new TestMembership(known.Permissions)
                : null
        );

    public bool IsAllowed(AuthorizationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Policy switch
        {
            PublicAttribute or WebhookAttribute => true,
            PermissionAttribute permission => HeldBy(request).Contains(permission.Name),
            _ => false,
        };
    }

    /// <summary>A run that came by HTTP carries its membership; one a test starts itself is only its principal.</summary>
    private static IReadOnlySet<string> HeldBy(AuthorizationRequest request) =>
        request switch
        {
            { Membership: TestMembership member } => member.Permissions,
            { Principal: TestPrincipal principal } => principal.Permissions,
            _ => new HashSet<string>(StringComparer.Ordinal),
        };

    private sealed record TestMembership(IReadOnlySet<string> Permissions) : Membership;
}
