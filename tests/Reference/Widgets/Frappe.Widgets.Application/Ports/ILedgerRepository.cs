using Frappe.Widgets.Domain.Ledger;

namespace Frappe.Widgets.Application.Ports;

internal interface ILedgerRepository
{
    void Add(LedgerEntry entry);
}
