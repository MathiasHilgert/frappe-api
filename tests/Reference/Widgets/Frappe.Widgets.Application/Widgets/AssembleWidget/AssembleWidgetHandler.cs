using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.AssembleWidget;

internal sealed class AssembleWidgetHandler(IWidgetRepository widgets, TimeProvider time)
    : ICommandHandler<AssembleWidget, Result<WidgetId>>
{
    public async ValueTask<Result<WidgetId>> Handle(AssembleWidget command, CancellationToken cancellationToken)
    {
        if (await widgets.HasWidgetNamedAsync(command.Name, cancellationToken))
            return WidgetErrors.NameTaken;

        var widget = Widget.Assemble(command.Name, command.Parts, time.GetUtcNow());
        if (widget.IsFailure)
            return widget.Error;

        widgets.Add(widget.Value);
        return widget.Value.Id;
    }
}
