using Frappe.Identity.Application.Legal;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Identity.Infrastructure.Persistence.Legal;

internal sealed class CurrentLegalDocuments(IdentityDbContext context) : ICurrentLegalDocuments
{
    public async Task<IReadOnlyList<CurrentLegalDocument>> ListAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        // There are a few versions of a couple of documents: they are told apart here, without their texts.
        var published = await context
            .LegalDocuments.AsNoTracking()
            .PublishedAt(now)
            .Select(document => new CurrentLegalDocument(document.Kind, document.Version, document.PublishedAt))
            .ToListAsync(cancellationToken);
        return [.. published.DistinctBy(document => document.Kind)];
    }
}
