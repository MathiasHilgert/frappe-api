using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.ShowPhoto;

internal sealed class ShowPhotoHandler(IWidgetRepository widgets, PhotoKeeper photos)
    : ICommandHandler<ShowPhoto, Result>
{
    public async ValueTask<Result> Handle(ShowPhoto command, CancellationToken cancellationToken)
    {
        var widget = await widgets.GetAsync(command.WidgetId, cancellationToken);
        if (widget is null)
            return WidgetErrors.NotFound(command.WidgetId);

        var before = widget.Photo;
        widget.ShowPhoto(command.Photo, command.Revision);
        photos.Shown(widget, before);
        return Result.Success;
    }
}
