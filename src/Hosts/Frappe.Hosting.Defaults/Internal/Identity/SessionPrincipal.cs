using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Hosting.Defaults.Internal.Identity;

/// <summary>A session as the platform itself knows it: who, and the tenant it is pinned to, if any.</summary>
internal sealed record SessionPrincipal(PrincipalKind Kind, string? SubjectId, TenantId? TenantId) : ICurrentPrincipal
{
    public static SessionPrincipal Anonymous { get; } =
        new(PrincipalKind.Anonymous, SubjectId: null, TenantId: null) { Actor = Actor.Anonymous };

    /// <summary>Always given: one worked out from the id would lose the name, and nobody would notice.</summary>
    public required Actor Actor { get; init; }

    public string? SessionId { get; init; }

    public DateTimeOffset? ProvenAt { get; init; }
}
