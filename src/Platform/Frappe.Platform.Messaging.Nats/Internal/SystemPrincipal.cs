using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Messaging.Nats.Internal;

/// <summary>A message is handled by the system, in the tenant its envelope names, or in none for a global one.</summary>
internal sealed record SystemPrincipal(TenantId? Tenant) : ICurrentPrincipal
{
    public PrincipalKind Kind => PrincipalKind.System;

    public Actor Actor => Actor.System;

    public string? SubjectId => "system";

    public string? SessionId => null;

    public DateTimeOffset? ProvenAt => null;

    public TenantId? TenantId => Tenant;
}
