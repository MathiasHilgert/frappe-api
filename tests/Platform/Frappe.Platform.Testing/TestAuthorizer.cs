using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Testing;

/// <summary>Grants exactly the permissions and memberships the test gave its principal.</summary>
internal sealed class TestAuthorizer : IAuthorizer
{
    public ValueTask<bool> IsAllowedAsync(AuthorizationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var session = request.Principal is TenantScopedPrincipal scoped ? scoped.Session : request.Principal;
        var allowed = request.Policy switch
        {
            PublicAttribute or WebhookAttribute => true,
            PermissionAttribute permission => session is TestPrincipal principal
                && principal.Permissions.Contains(permission.Name)
                && (principal.SteppedUp || !request.RequiresStepUp),
            _ => false,
        };
        return ValueTask.FromResult(allowed);
    }

    public ValueTask<bool> IsMemberAsync(
        ICurrentPrincipal principal,
        TenantId tenant,
        CancellationToken cancellationToken
    ) => ValueTask.FromResult(principal is TestPrincipal known && known.Memberships.Contains(tenant));
}
