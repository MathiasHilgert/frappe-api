using Frappe.Identity.Domain.Legal;

namespace Frappe.Identity.Application.Legal.ListLegalDocuments;

/// <summary>A document without its text.</summary>
/// <param name="Document">Which one it is.</param>
/// <param name="Version">The one in force.</param>
/// <param name="PublishedAt">Since when it is.</param>
internal sealed record LegalDocumentSummary(LegalDocumentKind Document, string Version, DateTimeOffset PublishedAt);
