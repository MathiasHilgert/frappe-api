using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Subjects;

internal sealed class SubjectRepository(IdentityDbContext context, IPersonalLookup lookup) : ISubjectRepository
{
    public Task<Subject?> FindByEmailAsync(Email email, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(email);
        var hash = lookup.HashInNoTenant(email.Value);
        return context.Subjects.FirstOrDefaultAsync(
            subject => EF.Property<byte[]>(subject.Account!, PersonalColumns.Lookup(nameof(Account.Email))) == hash,
            cancellationToken
        );
    }

    public void Add(Subject subject) => context.Subjects.Add(subject);
}
