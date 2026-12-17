using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Ledger;

namespace Frappe.Widgets.Infrastructure.Persistence.Ledger;

internal sealed class LedgerRepository(WidgetsDbContext context) : ILedgerRepository
{
    public void Add(LedgerEntry entry) => context.Ledger.Add(entry);
}
