using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Domain.Openings;

/// <summary>What a branch is at an instant: its doors, and each way of serving.</summary>
/// <param name="AsOf">The instant.</param>
/// <param name="BusinessDay">The day of work it is of. The small hours are of the day before.</param>
/// <param name="Branch">Whether the branch is open.</param>
/// <param name="Services">The same for every way of serving, also the ones it does not offer.</param>
internal sealed record OpeningStatus(
    DateTimeOffset AsOf,
    DateOnly BusinessDay,
    Openness Branch,
    IReadOnlyDictionary<Service, Openness> Services
);
