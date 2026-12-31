using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;

namespace Frappe.Branches.Application.Branches;

/// <summary>A branch as it is stored, all of it of the same moment.</summary>
/// <param name="Branch">The branch.</param>
/// <param name="Schedule">Everything about its time.</param>
/// <param name="HasStops">Whether its type goes from place to place, also when nobody chooses that type any
/// more.</param>
internal sealed record StoredBranch(Branch Branch, Schedule Schedule, bool HasStops);
