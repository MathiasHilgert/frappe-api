using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Identity.Infrastructure.Sessions;

/// <summary>Whoever holds a session. It is of no business: which ones they may enter is asked elsewhere.</summary>
/// <param name="Subject">Who they are.</param>
/// <param name="Session">The session.</param>
/// <param name="Name">Their name; none when they have no account.</param>
/// <param name="Proven">When they last proved who they are.</param>
internal sealed record SessionPrincipal(Guid Subject, Guid Session, string? Name, DateTimeOffset Proven)
    : ICurrentPrincipal
{
    public PrincipalKind Kind => PrincipalKind.User;

    public Actor Actor => Actor.Person(Subject.ToString("D"), Name);

    public string? SubjectId => Subject.ToString("D");

    public string? SessionId => Session.ToString("D");

    public DateTimeOffset? ProvenAt => Proven;

    public TenantId? TenantId => null;

    // A personal value never appears in a log or a debugger string.
    public override string ToString() => Actor.ToString();
}
