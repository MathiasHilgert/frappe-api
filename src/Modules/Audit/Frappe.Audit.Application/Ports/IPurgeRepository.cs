using Frappe.Audit.Domain.Retention;

namespace Frappe.Audit.Application.Ports;

internal interface IPurgeRepository
{
    /// <summary>The ones whose period may still be there, the oldest first.</summary>
    Task<IReadOnlyList<Purge>> ListOpenAsync(CancellationToken cancellationToken);

    void Add(Purge purge);
}
