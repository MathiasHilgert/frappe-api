using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Platform.Application.Abstractions.Authorization;

/// <summary>
/// A session acting in the tenant its request names, or in the one the server found for a request that names none. It
/// never comes from an "active tenant" held by the session.
/// </summary>
/// <param name="Session">The principal the authenticator returned, or an anonymous one.</param>
/// <param name="Tenant">The tenant of the work.</param>
public sealed record TenantScopedPrincipal(ICurrentPrincipal Session, TenantId Tenant) : ICurrentPrincipal
{
    /// <summary>
    /// What they are in it, read once for the request; <see langword="null"/> for whoever acts there without being a member:
    /// an anonymous caller, or a person entering the tenant.
    /// </summary>
    public Membership? Membership { get; init; }

    public PrincipalKind Kind => Session.Kind;

    public Actor Actor => Session.Actor;

    public string? SubjectId => Session.SubjectId;

    public string? SessionId => Session.SessionId;

    public DateTimeOffset? ProvenAt => Session.ProvenAt;

    public TenantId? TenantId => Tenant;
}
