using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Businesses.ListBusinesses;

/// <summary>A business of somebody as it is stored, with the name of its type in every language.</summary>
internal sealed record OwnedBusiness(
    BusinessId Id,
    string Name,
    string MainType,
    LocalizedText TypeName,
    Uri? LogoUrl,
    BusinessLife Life,
    OwnerRole Role
);
