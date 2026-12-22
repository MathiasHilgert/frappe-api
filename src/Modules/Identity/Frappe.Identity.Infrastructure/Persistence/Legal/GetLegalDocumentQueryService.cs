using Frappe.Identity.Application.Legal.GetLegalDocument;
using Frappe.Identity.Domain.Legal;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Legal;

internal sealed class GetLegalDocumentQueryService(IdentityDbContext context) : IGetLegalDocumentQueryService
{
    public Task<PublishedDocument?> GetAsync(
        LegalDocumentKind kind,
        DocumentVersion? version,
        DateTimeOffset now,
        CancellationToken cancellationToken
    ) =>
        context
            .LegalDocuments.AsNoTracking()
            .PublishedAt(now)
            .Where(document => document.Kind == kind && (version == null || document.Version == version))
            .Select(document => new PublishedDocument(document.Version.Value, document.PublishedAt, document.Text))
            .FirstOrDefaultAsync(cancellationToken);
}
