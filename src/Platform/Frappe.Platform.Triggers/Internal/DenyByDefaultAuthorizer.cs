using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>
/// The fail-closed authorizer used until an access module exists: it allows only <c>[Public]</c> and
/// <c>[Webhook]</c> messages. <c>[System]</c> never reaches an authorizer; the pipeline resolves it.
/// </summary>
internal sealed class DenyByDefaultAuthorizer : IAuthorizer
{
    public ValueTask<bool> IsAllowedAsync(AuthorizationRequest request, CancellationToken cancellationToken) =>
        ValueTask.FromResult(request.Policy is PublicAttribute or WebhookAttribute);

    public ValueTask<bool> IsMemberAsync(
        ICurrentPrincipal principal,
        TenantId tenant,
        CancellationToken cancellationToken
    ) => ValueTask.FromResult(false);
}
