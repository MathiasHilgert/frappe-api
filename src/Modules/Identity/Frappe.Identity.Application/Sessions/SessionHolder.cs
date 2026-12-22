using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Sessions;

/// <summary>Whose a session is going to be.</summary>
/// <param name="Id">The subject.</param>
/// <param name="SessionsValidFrom">No session of theirs that is older than this counts.</param>
internal sealed record SessionHolder(SubjectId Id, DateTimeOffset SessionsValidFrom)
{
    public static SessionHolder Of(Subject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        return new(subject.Id, subject.SessionsValidFrom);
    }
}
