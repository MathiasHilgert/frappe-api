using Frappe.Identity.Domain.Legal;

namespace Frappe.Identity.Application.Legal;

internal static class AcceptedDocuments
{
    /// <summary>Whether somebody who registers accepts the versions in force, and not some they had open for days.</summary>
    public static async Task<bool> AreInForceAsync(
        this ICurrentLegalDocuments documents,
        DocumentVersion terms,
        DocumentVersion privacy,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(documents);
        var current = await documents.ListAsync(now, cancellationToken);
        return IsInForce(LegalDocumentKind.Terms, terms) && IsInForce(LegalDocumentKind.Privacy, privacy);

        bool IsInForce(LegalDocumentKind kind, DocumentVersion accepted) =>
            current.Any(document => document.Kind == kind && document.Version == accepted);
    }
}
