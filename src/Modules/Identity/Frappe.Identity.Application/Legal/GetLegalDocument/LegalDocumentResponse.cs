using Frappe.Identity.Domain.Legal;

namespace Frappe.Identity.Application.Legal.GetLegalDocument;

/// <summary>A document, whole.</summary>
/// <param name="Document">Which one it is.</param>
/// <param name="Version">What an acceptance names.</param>
/// <param name="PublishedAt">Since when it is in force.</param>
/// <param name="Locale">The language of the text. It is not always the one asked for: a document may not have it.</param>
/// <param name="Text">The text, in Markdown.</param>
internal sealed record LegalDocumentResponse(
    LegalDocumentKind Document,
    string Version,
    DateTimeOffset PublishedAt,
    string Locale,
    string Text
);
