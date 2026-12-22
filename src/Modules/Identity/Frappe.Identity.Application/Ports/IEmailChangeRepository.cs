using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

internal interface IEmailChangeRepository
{
    Task<EmailChange?> GetAsync(EmailChangeId id, CancellationToken cancellationToken);

    /// <summary>That change, when it is of that subject.</summary>
    Task<EmailChange?> GetAsync(SubjectId subject, EmailChangeId id, CancellationToken cancellationToken);

    /// <summary>
    /// The same, held until the unit of work ends: whoever else gives a code of it, or asks for another, waits for
    /// their turn.
    /// </summary>
    Task<EmailChange?> GetHeldAsync(SubjectId subject, EmailChangeId id, CancellationToken cancellationToken);

    /// <summary>The last change, confirmed after that moment, of an account that had that address.</summary>
    Task<EmailChange?> FindByPreviousAsync(Email previous, DateTimeOffset after, CancellationToken cancellationToken);

    void Add(EmailChange change);

    /// <summary>Forgets every change of the subject nobody confirmed, but one.</summary>
    Task RemovePendingAsync(SubjectId subject, EmailChangeId kept, CancellationToken cancellationToken);

    /// <summary>
    /// Forgets every change of the subject nobody confirmed. Whoever ends every session of theirs does it, with the
    /// person held: it needs no moment, which two replicas may not agree on.
    /// </summary>
    Task RemovePendingAsync(SubjectId subject, CancellationToken cancellationToken);
}
