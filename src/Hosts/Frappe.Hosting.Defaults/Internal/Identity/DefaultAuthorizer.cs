using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.Options;

namespace Frappe.Hosting.Defaults.Internal.Identity;

/// <summary>
/// The authorizer of the Api until an access module registers its own: it denies everything that needs a
/// permission. With <see cref="DevelopmentOptions.AllowAll"/> on, it allows every authenticated user instead.
/// </summary>
internal sealed class DefaultAuthorizer(IOptions<DevelopmentOptions> options) : IAuthorizer
{
    public ValueTask<Membership?> FindMembershipAsync(
        ICurrentPrincipal principal,
        TenantId tenant,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(principal);
        return ValueTask.FromResult<Membership?>(MayDoAnything(principal) ? new Everything() : null);
    }

    public bool IsAllowed(AuthorizationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Policy is PublicAttribute or WebhookAttribute || MayDoAnything(request.Principal);
    }

    private bool MayDoAnything(ICurrentPrincipal principal) =>
        options.Value.AllowAll && principal.Kind == PrincipalKind.User;

    /// <summary>What everybody is in every tenant during development.</summary>
    private sealed record Everything : Membership;
}
