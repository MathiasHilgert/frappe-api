using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Features;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.ChoosePhoto;

internal sealed class ChoosePhotoHandler(IWidgetRepository widgets, IFeatureFlags features, PhotoKeeper photos)
    : ICommandHandler<ChoosePhoto, Result>
{
    public async ValueTask<Result> Handle(ChoosePhoto command, CancellationToken cancellationToken)
    {
        if (!await features.IsEnabledAsync(WidgetPhotos.Feature, cancellationToken))
            return WidgetErrors.PhotosOff;

        var widget = await widgets.GetAsync(command.WidgetId, cancellationToken);
        if (widget is null)
            return WidgetErrors.NotFound(command.WidgetId);

        var waiting = widget.NextPhoto;
        var chosen = widget.ChoosePhoto(command.PhotoId);
        if (chosen.IsSuccess)
            photos.Chosen(widget, waiting);

        return chosen;
    }
}
