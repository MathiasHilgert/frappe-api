using Frappe.Identity.Domain.Legal;
using Frappe.Platform.Application.Abstractions;

namespace Frappe.Identity.Application.Profile.GetProfile;

/// <summary>What is known of whoever is signed in.</summary>
/// <param name="Id">What other parts of the platform call them.</param>
/// <param name="GivenName">Their name.</param>
/// <param name="FamilyName">Their family name; none when they gave none.</param>
/// <param name="Email">What they sign in with.</param>
/// <param name="Locale">The language they are written in.</param>
/// <param name="PendingDocuments">The documents in force they have not accepted yet. Nothing is blocked
/// meanwhile.</param>
/// <param name="Version">What a change sends as <c>If-Match</c>.</param>
internal sealed record ProfileResponse(
    Guid Id,
    string GivenName,
    string? FamilyName,
    string Email,
    string Locale,
    IReadOnlyList<ProfileResponse.PendingDocument> PendingDocuments,
    long Version
) : IRevised
{
    // A version of the terms that is published leaves the account as it was, and changes what this says.
    string IRevised.Revision =>
        string.Join(',', PendingDocuments.Select(pending => $"{pending.Document}:{pending.Version}"));

    /// <summary>Which one, and nothing of the person: this is what a log would keep.</summary>
    public override string ToString() => $"{nameof(ProfileResponse)} {Id:D}";

    /// <summary>A version to show and to accept.</summary>
    internal sealed record PendingDocument(LegalDocumentKind Document, string Version);
}
