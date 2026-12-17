using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Ledger;

namespace Frappe.Widgets.Application.Ledger.RecordLedgerEntry;

internal sealed class RecordLedgerEntryHandler(ILedgerRepository ledger, TimeProvider time)
    : ICommandHandler<RecordLedgerEntry, Result>
{
    public ValueTask<Result> Handle(RecordLedgerEntry command, CancellationToken cancellationToken)
    {
        ledger.Add(LedgerEntry.Record(command.WidgetId, command.Kind, time.GetUtcNow()));
        return ValueTask.FromResult(Result.Success);
    }
}
