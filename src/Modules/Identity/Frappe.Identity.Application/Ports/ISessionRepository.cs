using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

internal interface ISessionRepository
{
    Task<Session?> GetAsync(SessionId id, CancellationToken cancellationToken);

    /// <summary>That session, when it is of that subject.</summary>
    Task<Session?> GetAsync(SubjectId subject, SessionId id, CancellationToken cancellationToken);

    void Add(Session session);

    /// <summary>Closes that session, when it is of that subject. Says whether there was one.</summary>
    Task<bool> RemoveAsync(SubjectId subject, SessionId id, CancellationToken cancellationToken);

    /// <summary>Closes every session of the subject but one.</summary>
    Task RemoveOthersAsync(SubjectId subject, SessionId kept, CancellationToken cancellationToken);

    /// <summary>Closes every session of the subject.</summary>
    Task RemoveAllAsync(SubjectId subject, CancellationToken cancellationToken);
}
