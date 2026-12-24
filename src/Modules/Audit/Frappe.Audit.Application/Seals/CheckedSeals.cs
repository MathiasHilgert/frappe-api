using Frappe.Audit.Domain.Seals;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Audit.Application.Seals;

/// <summary>How some seals were found.</summary>
/// <param name="Broken">What does not hold.</param>
/// <param name="OnlySigned">How many could not be compared with what they cover: it was of a database that is no more.</param>
/// <param name="Erased">Whoever was erased, and explains that something is not there.</param>
internal sealed record CheckedSeals(
    IReadOnlyList<BrokenSeal> Broken,
    int OnlySigned,
    IReadOnlyCollection<ActorReference> Erased
);
