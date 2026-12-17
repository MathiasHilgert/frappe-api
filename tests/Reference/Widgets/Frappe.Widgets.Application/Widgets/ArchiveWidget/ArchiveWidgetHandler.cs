using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.ArchiveWidget;

internal sealed class ArchiveWidgetHandler(IWidgetRepository widgets, TimeProvider time)
    : ICommandHandler<ArchiveWidget, Result>
{
    public async ValueTask<Result> Handle(ArchiveWidget command, CancellationToken cancellationToken)
    {
        var widget = await widgets.GetAsync(command.WidgetId, cancellationToken);
        if (widget is null)
            return WidgetErrors.NotFound(command.WidgetId);

        return widget.Archive(time.GetUtcNow());
    }
}
