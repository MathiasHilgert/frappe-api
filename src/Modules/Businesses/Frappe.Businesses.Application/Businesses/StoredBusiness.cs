using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Businesses;

/// <summary>A business as it is stored, for one of its owners.</summary>
/// <param name="Life">What happened to it.</param>
/// <param name="Role">What that person is in it.</param>
/// <param name="TransferOffer">The offer of the business that waits for an answer, if any.</param>
/// <param name="IsOfferedToThem">Whether it is offered to that person.</param>
/// <param name="Profile">What it says of itself.</param>
/// <param name="TypeNames">The name of each of its types by code, in every language, also of one no longer offered.</param>
internal sealed record StoredBusiness(
    BusinessLife Life,
    OwnerRole Role,
    OwnershipTransferOffer? TransferOffer,
    bool IsOfferedToThem,
    Profile Profile,
    IReadOnlyDictionary<string, LocalizedText> TypeNames
);
