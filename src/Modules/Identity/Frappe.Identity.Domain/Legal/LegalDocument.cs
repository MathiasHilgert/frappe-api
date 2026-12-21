using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Legal;

/// <summary>
/// One version of a text people accept. Whoever runs the platform adds the row to the database; the application only
/// reads it. A published one never changes, because people accepted those words: a correction is another version.
/// </summary>
internal sealed class LegalDocument
{
    private LegalDocument(
        LegalDocumentKind kind,
        DocumentVersion version,
        LocalizedText text,
        DateTimeOffset publishedAt
    )
    {
        Kind = kind;
        Version = version;
        Text = text;
        PublishedAt = publishedAt;
    }

    public LegalDocumentKind Kind { get; private set; }

    public DocumentVersion Version { get; private set; }

    /// <summary>The whole text in Markdown, by language.</summary>
    public LocalizedText Text { get; private set; }

    /// <summary>From when it is the one people accept. Until then nobody sees it.</summary>
    public DateTimeOffset PublishedAt { get; private set; }
}
