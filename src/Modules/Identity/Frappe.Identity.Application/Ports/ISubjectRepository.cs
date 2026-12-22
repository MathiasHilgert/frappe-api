using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

internal interface ISubjectRepository
{
    Task<Subject?> FindByEmailAsync(Email email, CancellationToken cancellationToken);

    void Add(Subject subject);
}
