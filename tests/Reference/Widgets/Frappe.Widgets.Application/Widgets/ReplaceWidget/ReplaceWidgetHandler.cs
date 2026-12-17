using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.ReplaceWidget;

/// <summary>
/// Calls two other handlers. Inner calls join the trigger's unit of work: both changes commit together, or
/// neither does.
/// </summary>
internal sealed class ReplaceWidgetHandler(
    ICommandHandler<ArchiveWidget.ArchiveWidget, Result> archive,
    ICommandHandler<AssembleWidget.AssembleWidget, Result<WidgetId>> assemble
) : ICommandHandler<ReplaceWidget, Result<WidgetId>>
{
    public async ValueTask<Result<WidgetId>> Handle(ReplaceWidget command, CancellationToken cancellationToken)
    {
        var archived = await archive.Handle(new(command.Replaced), cancellationToken);
        if (archived.IsFailure)
            return archived.Error;

        return await assemble.Handle(new(command.Name, command.Parts), cancellationToken);
    }
}
