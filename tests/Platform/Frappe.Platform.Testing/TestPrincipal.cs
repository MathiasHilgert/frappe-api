using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Testing;

/// <summary>A caller built without a real login: a tenant and exactly the permissions the test lists.</summary>
public sealed record TestPrincipal(
    PrincipalKind Kind,
    string? SubjectId,
    TenantId? TenantId,
    IReadOnlySet<string> Permissions
) : ICurrentPrincipal
{
    /// <summary>The tenants an unpinned session is a member of.</summary>
    public IReadOnlySet<TenantId> Memberships { get; init; } = new HashSet<TenantId>();

    /// <summary>What a person would call them.</summary>
    public string? Name { get; init; }

    public Actor Actor => Actor.Of(Kind, SubjectId) with { Name = Name };

    public string? SessionId { get; init; }

    public DateTimeOffset? ProvenAt { get; init; }
}
