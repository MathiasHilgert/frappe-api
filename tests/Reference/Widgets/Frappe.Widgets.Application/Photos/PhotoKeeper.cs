using Frappe.Media.Contracts.Commands;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos;

/// <summary>Tells Media which pictures the widgets use, and which they do no more: it deletes those that nobody uses.</summary>
internal sealed class PhotoKeeper(IMessageSender sender)
{
    /// <summary>Another photo was chosen. One that was still being prepared is not waited for any more.</summary>
    /// <param name="widget">The widget, once the photo is chosen.</param>
    /// <param name="waiting">The one it was waiting for before.</param>
    public void Chosen(Widget widget, PhotoId? waiting)
    {
        if (widget.NextPhoto == waiting)
            return;

        if (widget.NextPhoto is { } next)
            sender.Send(
                new UsePictureV1(
                    next.Value,
                    WidgetPhotos.UseOf(widget.Id),
                    widget.PhotoRevision.Value,
                    WithInline: false
                )
            );

        Leave(widget, waiting);
    }

    /// <summary>A photo is seen, in place of the one before.</summary>
    public void Shown(Widget widget, PhotoId? before) => Leave(widget, before);

    /// <summary>With the revision of the widget, so that a photo it leaves and takes again ends up as the last one says.</summary>
    private void Leave(Widget widget, PhotoId? photo)
    {
        if (photo is { } left && left != widget.Photo && left != widget.NextPhoto)
        {
            sender.Send(new RetirePictureV1(left.Value, WidgetPhotos.UseOf(widget.Id), widget.PhotoRevision.Value));
        }
    }
}
