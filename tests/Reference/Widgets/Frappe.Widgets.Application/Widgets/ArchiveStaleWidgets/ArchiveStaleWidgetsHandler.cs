using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;

namespace Frappe.Widgets.Application.Widgets.ArchiveStaleWidgets;

internal sealed class ArchiveStaleWidgetsHandler(IWidgetRepository widgets, TimeProvider time)
    : ICommandHandler<ArchiveStaleWidgets, Result>
{
    // One transaction, so a bounded batch: what is left waits for the next tick.
    private const int BatchSize = 100;

    private static readonly TimeSpan StaleAfter = TimeSpan.FromDays(365);

    public async ValueTask<Result> Handle(ArchiveStaleWidgets command, CancellationToken cancellationToken)
    {
        var stale = await widgets.ListUntouchedSinceAsync(command.AsOf - StaleAfter, BatchSize, cancellationToken);
        foreach (var widget in stale)
        {
            var archived = widget.Archive(time.GetUtcNow());
            if (archived.IsFailure)
                return archived;
        }

        return Result.Success;
    }
}
