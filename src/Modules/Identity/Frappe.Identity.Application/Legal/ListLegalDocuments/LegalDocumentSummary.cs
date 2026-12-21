namespace Frappe.Identity.Application.Legal.ListLegalDocuments;

/// <summary>A document without its text.</summary>
/// <param name="Document"><c>terms</c> or <c>privacy</c>.</param>
/// <param name="Version">The one in force.</param>
/// <param name="PublishedAt">Since when it is.</param>
internal sealed record LegalDocumentSummary(string Document, string Version, DateTimeOffset PublishedAt);
