using Frappe.Identity.Application.Legal;
using Frappe.Identity.Application.Profile.GetProfile;
using Frappe.Identity.Domain.Subjects;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Subjects;

internal sealed class GetProfileQueryService(IdentityDbContext context, ICurrentLegalDocuments documents)
    : IGetProfileQueryService
{
    public async Task<ProfileResponse?> GetAsync(SubjectId id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        // Personal data is decrypted as an entity is loaded, so the whole one is.
        var subject = await context
            .Subjects.AsNoTracking()
            .FirstOrDefaultAsync(subject => subject.Id == id, cancellationToken);
        if (subject is not { Account: { GivenName: { } givenName, Email: { } email } account })
            return null;

        var pending = (await documents.ListAsync(now, cancellationToken))
            .Where(document =>
                !subject.Acceptances.Any(one => one.Kind == document.Kind && one.Version == document.Version)
            )
            .OrderBy(document => document.Kind)
            .Select(document => new ProfileResponse.PendingDocument(document.Kind, document.Version.Value));
        return new(
            id.Value,
            givenName.Value,
            account.FamilyName?.Value,
            email.Value,
            account.Locale.Value,
            [.. pending],
            subject.Version
        );
    }
}
