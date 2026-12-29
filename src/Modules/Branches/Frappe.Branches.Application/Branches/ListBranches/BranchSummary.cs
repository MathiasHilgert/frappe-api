using Frappe.Branches.Application.Schedules;
using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Branches.ListBranches;

/// <summary>A branch in the list of its business.</summary>
/// <param name="Id">What names it in every route.</param>
/// <param name="Name">What it is called.</param>
/// <param name="Type">How it is set up.</param>
/// <param name="Locality">Its city or its town.</param>
/// <param name="State">Where it is in its life.</param>
/// <param name="Missing">What it lacks to be put in service, all of it.</param>
/// <param name="Opening">Whether its doors are open now, and until when.</param>
internal sealed record BranchSummary(
    Guid Id,
    string Name,
    string Type,
    NamedLocality Locality,
    BranchState State,
    IReadOnlyList<Missing> Missing,
    ShownOpenness Opening
);
