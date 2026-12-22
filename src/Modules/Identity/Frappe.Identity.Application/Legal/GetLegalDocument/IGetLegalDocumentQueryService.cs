using Frappe.Identity.Domain.Legal;

namespace Frappe.Identity.Application.Legal.GetLegalDocument;

internal interface IGetLegalDocumentQueryService
{
    /// <summary>That version, or the last published one; none when it is not published at <paramref name="now"/>.</summary>
    Task<PublishedDocument?> GetAsync(
        LegalDocumentKind kind,
        DocumentVersion? version,
        DateTimeOffset now,
        CancellationToken cancellationToken
    );
}
