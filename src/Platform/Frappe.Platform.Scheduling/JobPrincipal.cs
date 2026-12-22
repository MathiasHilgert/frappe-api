using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Scheduling;

/// <summary>A global job runs as the system and in no tenant: row-level security denies it every tenant's rows.</summary>
internal sealed record JobPrincipal : ICurrentPrincipal
{
    public PrincipalKind Kind => PrincipalKind.System;

    public Actor Actor => Actor.System;

    public string? SubjectId => "system";

    public string? SessionId => null;

    public DateTimeOffset? ProvenAt => null;

    public TenantId? TenantId => null;
}
