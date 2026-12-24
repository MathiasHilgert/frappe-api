using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Identity.Application.Sessions;

/// <summary>Whose a session is going to be.</summary>
/// <param name="Id">The subject.</param>
/// <param name="SessionsValidFrom">No session of theirs that is older than this counts.</param>
/// <param name="Person">Who they are, for the audit.</param>
internal sealed record SessionHolder(SubjectId Id, DateTimeOffset SessionsValidFrom, Actor Person)
{
    public static SessionHolder Of(Subject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        string?[] names = [subject.Account?.GivenName?.Value, subject.Account?.FamilyName?.Value];
        var name = string.Join(' ', names.OfType<string>());
        return new(
            subject.Id,
            subject.SessionsValidFrom,
            Actor.Person(subject.Id.Value.ToString("D"), name.Length == 0 ? null : name)
        );
    }
}
