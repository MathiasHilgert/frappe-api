using Frappe.Branches.Domain.Options;
using Frappe.Branches.Domain.Places;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Branches;

/// <summary>A branch to create, with what its type proposes and what its city says.</summary>
internal sealed record BranchDraft(
    BranchName Name,
    BranchTypeCode Type,
    IReadOnlyCollection<Service> Offers,
    bool IsAddressPublic,
    CountryCode Country,
    LocalityCode Locality,
    CurrencyCode Currency,
    Locale Language
);
