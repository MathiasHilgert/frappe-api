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
    public ValueTask<bool> IsAllowedAsync(AuthorizationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var allowed =
            request.Policy is PublicAttribute or WebhookAttribute
            || (options.Value.AllowAll && request.Principal.Kind == PrincipalKind.User);
        return ValueTask.FromResult(allowed);
    }

    public ValueTask<bool> IsMemberAsync(
        ICurrentPrincipal principal,
        TenantId tenant,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(principal);
        return ValueTask.FromResult(options.Value.AllowAll && principal.Kind == PrincipalKind.User);
    }
}
