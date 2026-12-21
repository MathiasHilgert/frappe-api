using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

internal interface IEmailChangeRepository
{
    Task<EmailChange?> GetAsync(EmailChangeId id, CancellationToken cancellationToken);

    /// <summary>That change, when it is of that subject.</summary>
    Task<EmailChange?> GetAsync(SubjectId subject, EmailChangeId id, CancellationToken cancellationToken);

    /// <summary>The last change, confirmed after that moment, of an account that had that address.</summary>
    Task<EmailChange?> FindByPreviousAsync(Email previous, DateTimeOffset after, CancellationToken cancellationToken);

    void Add(EmailChange change);

    /// <summary>Forgets every change of the subject nobody confirmed, but one.</summary>
    Task RemovePendingAsync(SubjectId subject, EmailChangeId kept, CancellationToken cancellationToken);
}
