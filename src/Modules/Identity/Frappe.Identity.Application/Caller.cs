using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Identity.Application;

/// <summary>Who asks, and with which session, comes from the session and never from the request.</summary>
internal static class Caller
{
    public static SubjectId Subject(this ICurrentPrincipal principal) => new(Guid.Parse(principal.SubjectId!));

    public static SessionId Session(this ICurrentPrincipal principal) => new(Guid.Parse(principal.SessionId!));
}
