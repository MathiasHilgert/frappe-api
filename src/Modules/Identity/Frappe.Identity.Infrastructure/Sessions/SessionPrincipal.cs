using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Identity.Infrastructure.Sessions;

/// <summary>Whoever holds a session. It is of no business: which ones they may enter is asked elsewhere.</summary>
internal sealed record SessionPrincipal(Guid Subject, Guid Session, DateTimeOffset Proven) : ICurrentPrincipal
{
    public PrincipalKind Kind => PrincipalKind.User;

    public string? SubjectId => Subject.ToString("D");

    public string? SessionId => Session.ToString("D");

    public DateTimeOffset? ProvenAt => Proven;

    public TenantId? TenantId => null;
}
