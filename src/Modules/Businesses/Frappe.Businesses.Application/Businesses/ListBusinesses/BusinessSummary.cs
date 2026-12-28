using Frappe.Businesses.Domain.Businesses;

namespace Frappe.Businesses.Application.Businesses.ListBusinesses;

/// <summary>A business of the caller, to choose which one to enter.</summary>
/// <param name="Id">What names it in every route.</param>
/// <param name="Name">What it is called.</param>
/// <param name="MainType">What it is above all.</param>
/// <param name="State">Where it is in its life.</param>
/// <param name="ClosesOn">When it closes for good, while it is being closed.</param>
/// <param name="Role">What the caller is in it.</param>
internal sealed record BusinessSummary(
    Guid Id,
    string Name,
    NamedType MainType,
    BusinessState State,
    DateTimeOffset? ClosesOn,
    OwnerRole Role
);
