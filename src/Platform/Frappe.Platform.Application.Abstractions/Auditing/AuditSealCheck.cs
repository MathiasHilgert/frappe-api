using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Platform.Application.Abstractions.Auditing;

/// <summary>How a seal was found.</summary>
/// <param name="Problems">What is not as it says.</param>
/// <param name="IsCompared">
/// Whether what it covers was read again. It cannot be when it speaks of the transactions of a database that is no more: its
/// signature and its place in the chain are all there is to look at.
/// </param>
/// <param name="Erased">Whoever was erased, and explains that something personal is not there.</param>
public sealed record AuditSealCheck(
    IReadOnlyList<AuditSealProblem> Problems,
    bool IsCompared,
    IReadOnlyCollection<ActorReference> Erased
);
