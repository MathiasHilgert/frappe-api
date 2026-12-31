using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Application.Branches;

/// <summary>A branch as it is stored, without its schedule.</summary>
/// <param name="Branch">The branch.</param>
/// <param name="HasStops">Whether its type goes from place to place, also when nobody chooses that type any
/// more.</param>
internal sealed record TypedBranch(Branch Branch, bool HasStops);
