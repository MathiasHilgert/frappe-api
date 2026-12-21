using Frappe.Identity.Domain.Legal;

namespace Frappe.Identity.Domain.Subjects;

/// <summary>That a person accepted one version of a document, and when.</summary>
internal sealed class LegalAcceptance
{
    private LegalAcceptance(LegalDocumentKind kind, DocumentVersion version, DateTimeOffset acceptedAt)
    {
        Kind = kind;
        Version = version;
        AcceptedAt = acceptedAt;
    }

    public LegalDocumentKind Kind { get; private set; }

    public DocumentVersion Version { get; private set; }

    public DateTimeOffset AcceptedAt { get; private set; }

    public static LegalAcceptance Of(LegalDocumentKind kind, DocumentVersion version, DateTimeOffset at) =>
        new(kind, version, at);
}
