using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Businesses;

/// <summary>A business as it is stored, for one of its owners.</summary>
/// <param name="Life">What happened to it.</param>
/// <param name="Role">What that person is in it.</param>
/// <param name="Profile">What it says of itself.</param>
/// <param name="TypeNames">The name of each of its types by code, in every language, also of one no longer offered.</param>
internal sealed record StoredBusiness(
    BusinessLife Life,
    OwnerRole Role,
    Profile Profile,
    IReadOnlyDictionary<string, LocalizedText> TypeNames
);
