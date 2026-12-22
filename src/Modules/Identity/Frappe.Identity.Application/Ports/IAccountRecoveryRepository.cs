using Frappe.Identity.Domain.Recoveries;

namespace Frappe.Identity.Application.Ports;

internal interface IAccountRecoveryRepository
{
    Task<bool> HasAsync(AccountRecoveryId id, CancellationToken cancellationToken);

    void Add(AccountRecovery recovery);
}
