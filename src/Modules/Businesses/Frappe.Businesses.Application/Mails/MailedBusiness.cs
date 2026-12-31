using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Mails;

/// <summary>What a mail says of a business, and who is told what happens in it.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Language">The language it writes in.</param>
/// <param name="Life">What happened to it.</param>
/// <param name="PrimaryOwnerId">Its primary owner; none once it was erased.</param>
/// <param name="Owners">Everybody who owns it now, the primary one too.</param>
/// <param name="TransferOffer">The offer of the business that waits for an answer, if any.</param>
/// <param name="Logo">Its logo, in PNG, if it has one.</param>
internal sealed record MailedBusiness(
    string Name,
    Locale Language,
    BusinessLife Life,
    PersonId? PrimaryOwnerId,
    IReadOnlyList<PersonId> Owners,
    OwnershipTransferOffer? TransferOffer,
    byte[]? Logo
)
{
    /// <summary>That offer, if it still waits. Another one, also to the same person, has mails of its own.</summary>
    public OwnershipTransferOffer? Offer(OwnershipTransferOfferId id, DateTimeOffset now) =>
        TransferOffer is { } offer && offer.Id == id && offer.WaitsAt(now) ? offer : null;
}
