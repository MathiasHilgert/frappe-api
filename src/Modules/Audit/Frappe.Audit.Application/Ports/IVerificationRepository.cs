using Frappe.Audit.Domain.Seals;

namespace Frappe.Audit.Application.Ports;

internal interface IVerificationRepository
{
    /// <summary>The seals that did not hold the last time somebody read them.</summary>
    Task<IReadOnlyList<SealNumber>> LastBrokenAsync(CancellationToken cancellationToken);

    void Add(Verification verification);
}
