using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Options.ListBranchOptions;

/// <summary>A type of branch.</summary>
/// <param name="Code">What a branch says it is. It never changes.</param>
/// <param name="Name">Its name.</param>
/// <param name="Description">What makes somebody choose it.</param>
/// <param name="Proposes">The ways of serving a new branch starts with. Its owner changes them.</param>
/// <param name="ShowsAddress">Whether the address starts public. Its owner changes it.</param>
/// <param name="HasStops">Whether it goes from place to place: it has stops, and no address nor hours.</param>
/// <param name="IsRetired">Whether it is there only to name what somebody chose before: nobody chooses it now.</param>
internal sealed record BranchTypeOption(
    string Code,
    string Name,
    string Description,
    IReadOnlyList<Service> Proposes,
    bool ShowsAddress,
    bool HasStops,
    bool IsRetired
);
