using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// A session acting in the tenant its request names. The tenant always comes from the request, never from an
/// "active tenant" held by the session.
/// </summary>
/// <param name="Session">The principal the authenticator returned, or an anonymous one.</param>
/// <param name="Tenant">The tenant of the request.</param>
public sealed record TenantScopedPrincipal(ICurrentPrincipal Session, TenantId Tenant) : ICurrentPrincipal
{
    public PrincipalKind Kind => Session.Kind;

    public Actor Actor => Session.Actor;

    public string? SubjectId => Session.SubjectId;

    public string? SessionId => Session.SessionId;

    public DateTimeOffset? ProvenAt => Session.ProvenAt;

    public TenantId? TenantId => Tenant;
}
