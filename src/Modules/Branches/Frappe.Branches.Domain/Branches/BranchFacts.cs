using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches;

/// <summary>
/// What other modules hear of a branch, whole: whoever missed one hears it all in the next. Neither its address nor its
/// contact, which may be of a person, nor why it closed, which is for its owner.
/// </summary>
internal sealed record BranchFacts(
    BranchState State,
    DateOnly? LastDay,
    BranchName Name,
    BranchTypeCode Type,
    IReadOnlyList<Service> Offers,
    CountryCode Country,
    LocalityCode Locality,
    Neighbourhood? Neighbourhood,
    bool IsAddressPublic,
    CurrencyCode Currency,
    Locale Language,
    IReadOnlyList<TagCode> Tags
);
