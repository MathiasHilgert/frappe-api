using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Hosting.Defaults.Internal.Identity;

/// <summary>A session as the platform itself knows it: who, and the tenant it is pinned to, if any.</summary>
internal sealed record SessionPrincipal(PrincipalKind Kind, string? SubjectId, TenantId? TenantId) : ICurrentPrincipal
{
    public static SessionPrincipal Anonymous { get; } = new(PrincipalKind.Anonymous, SubjectId: null, TenantId: null);

    public Actor Actor { get; init; } = Actor.Of(Kind, SubjectId);

    public string? SessionId { get; init; }

    public DateTimeOffset? ProvenAt { get; init; }
}
