using Frappe.Audit.Domain.Erasures;

namespace Frappe.Audit.Application.Ports;

internal interface IErasureRepository
{
    Task<Erasure?> GetAsync(ErasureId id, CancellationToken cancellationToken);

    void Add(Erasure erasure);
}
