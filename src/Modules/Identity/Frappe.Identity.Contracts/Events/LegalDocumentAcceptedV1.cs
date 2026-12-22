using Frappe.Platform.Contracts;

namespace Frappe.Identity.Contracts.Events;

/// <summary>
/// Somebody accepted a version of the terms or of the privacy policy. What they accepted to register may arrive
/// before the event of the registration, and its moment is earlier: that of the request, not that of the account.
/// </summary>
/// <param name="AccountId">Whose account it is: what the principal of their requests says as its subject.</param>
/// <param name="Document"><c>terms</c> or <c>privacy</c>.</param>
/// <param name="Version">Which version.</param>
/// <param name="AcceptedAt">When.</param>
[Event("identity.legal_document.accepted", IsGlobal = true)]
public sealed record LegalDocumentAcceptedV1(Guid AccountId, string Document, string Version, DateTimeOffset AcceptedAt)
    : IIntegrationEvent;
