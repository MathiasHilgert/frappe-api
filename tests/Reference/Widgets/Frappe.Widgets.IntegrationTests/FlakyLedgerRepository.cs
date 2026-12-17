using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Widgets.Domain.Ledger;
using Frappe.Widgets.Infrastructure.Persistence.Ledger;

namespace Frappe.Widgets.IntegrationTests;

internal sealed class FlakyLedgerRepository(LedgerRepository inner, LedgerFaults faults, ICurrentPrincipal principal)
    : ILedgerRepository
{
    public void Add(LedgerEntry entry)
    {
        if (principal.TenantId is { } tenant && faults.ShouldFail(tenant))
            // Not a database failure: the unit of work does not retry it, so the message itself is redelivered.
            throw new InvalidOperationException("The ledger broke.");

        inner.Add(entry);
    }
}
