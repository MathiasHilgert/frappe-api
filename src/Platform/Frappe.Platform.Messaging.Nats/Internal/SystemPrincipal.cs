using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>A message is handled by the system, in the tenant its envelope names, or in none for a global event.</summary>
internal sealed record SystemPrincipal(TenantId? Tenant) : ICurrentPrincipal
{
    public PrincipalKind Kind => PrincipalKind.System;

    public string? SubjectId => "system";

    public TenantId? TenantId => Tenant;
}
