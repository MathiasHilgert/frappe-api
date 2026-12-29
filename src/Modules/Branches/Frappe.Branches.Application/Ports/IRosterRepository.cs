using Frappe.Branches.Domain.Rosters;

namespace Frappe.Branches.Application.Ports;

internal interface IRosterRepository
{
    /// <summary>
    /// Holds the row of the business until the work ends, and says how many branches it may have. It goes before anything else
    /// that is held.
    /// </summary>
    Task<int> HoldAsync(RosterId business, CancellationToken cancellationToken);

    /// <summary>
    /// The same, for work that runs by itself in every business. It says whether there is a row: one that never had a branch has none, and
    /// is left as it is.
    /// </summary>
    Task<bool> HoldIfThereAsync(RosterId business, CancellationToken cancellationToken);

    /// <summary>The same, to change it.</summary>
    Task<Roster> GetHeldAsync(RosterId business, CancellationToken cancellationToken);

    /// <summary>How many of its branches count. One closed for good does not.</summary>
    Task<int> CountAsync(CancellationToken cancellationToken);
}
