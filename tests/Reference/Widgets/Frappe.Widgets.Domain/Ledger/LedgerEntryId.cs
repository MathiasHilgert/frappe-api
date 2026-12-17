using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Ledger;

internal readonly record struct LedgerEntryId(Guid Value) : IValueObject<Guid>
{
    public static LedgerEntryId New() => new(Guid.CreateVersion7());
}
