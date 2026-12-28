using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.RefusePhoto;

internal sealed class RefusePhotoHandler(IWidgetRepository widgets) : ICommandHandler<RefusePhoto, Result>
{
    public async ValueTask<Result> Handle(RefusePhoto command, CancellationToken cancellationToken)
    {
        var widget = await widgets.GetAsync(command.WidgetId, cancellationToken);
        if (widget is null)
            return WidgetErrors.NotFound(command.WidgetId);

        widget.RefusePhoto(command.PhotoId, command.Revision);
        return Result.Success;
    }
}
