using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Ledger;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Ledger.InspectWidget;

internal sealed class InspectWidgetHandler(IWidgetRepository widgets, ILedgerRepository ledger, TimeProvider time)
    : ICommandHandler<InspectWidget, Result>
{
    public async ValueTask<Result> Handle(InspectWidget command, CancellationToken cancellationToken)
    {
        if (await widgets.GetAsync(command.WidgetId, cancellationToken) is null)
            return WidgetErrors.NotFound(command.WidgetId);

        ledger.Add(LedgerEntry.Record(command.WidgetId, LedgerKind.Inspected, time.GetUtcNow()));
        return Result.Success;
    }
}
