using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

internal interface ISubjectRepository
{
    /// <summary>The subject, to read it.</summary>
    Task<Subject?> GetAsync(SubjectId id, CancellationToken cancellationToken);

    /// <summary>
    /// The subject, held until the unit of work ends: whoever else means to change it, or to open a session with what
    /// it has, waits. Whoever changes from when its sessions count reads the clock after this, never before: a session
    /// that was being opened is then older than the change.
    /// </summary>
    Task<Subject?> GetHeldAsync(SubjectId id, CancellationToken cancellationToken);

    /// <summary>The same, by the address of their account.</summary>
    Task<Subject?> FindHeldByEmailAsync(Email email, CancellationToken cancellationToken);

    /// <summary>
    /// What is kept of the password of an address; none when it has no account, or no password. It reads that and
    /// nothing else of the person, so an address with an account takes no longer to answer.
    /// </summary>
    Task<KeptPassword?> FindPasswordAsync(Email email, CancellationToken cancellationToken);

    Task<Subject?> FindByEmailAsync(Email email, CancellationToken cancellationToken);

    void Add(Subject subject);
}
