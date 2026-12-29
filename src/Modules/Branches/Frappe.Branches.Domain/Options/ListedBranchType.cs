using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Options;

/// <summary>What the file says of a type of branch.</summary>
internal sealed record ListedBranchType(
    LocalizedText Name,
    LocalizedText Description,
    IReadOnlyList<Service> Proposes,
    bool ShowsAddress,
    bool HasStops
);
