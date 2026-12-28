using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Mails;

/// <summary>What a mail says of a business, and who is told what happens in it.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Language">The language it writes in.</param>
/// <param name="Life">What happened to it.</param>
/// <param name="PrimaryOwnerId">Its primary owner; none once it was erased.</param>
/// <param name="TransferOffer">The offer of the business that waits for an answer, if any.</param>
/// <param name="Logo">Its logo, in PNG, if it has one.</param>
internal sealed record MailedBusiness(
    string Name,
    Locale Language,
    BusinessLife Life,
    PersonId? PrimaryOwnerId,
    OwnershipTransferOffer? TransferOffer,
    byte[]? Logo
)
{
    /// <summary>The offer that waits for that person, if there is one.</summary>
    public OwnershipTransferOffer? OfferTo(PersonId person, DateTimeOffset now) =>
        TransferOffer is { } offer && offer.PersonId == person && offer.WaitsAt(now) ? offer : null;
}
