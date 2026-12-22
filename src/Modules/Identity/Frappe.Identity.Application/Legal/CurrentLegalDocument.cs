using Frappe.Identity.Domain.Legal;

namespace Frappe.Identity.Application.Legal;

/// <summary>The version of a document that is in force.</summary>
internal sealed record CurrentLegalDocument(
    LegalDocumentKind Kind,
    DocumentVersion Version,
    DateTimeOffset PublishedAt
);
