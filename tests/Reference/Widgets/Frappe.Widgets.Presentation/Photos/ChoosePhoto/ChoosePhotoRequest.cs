using System.Text.Json.Serialization;
using Frappe.Widgets.Domain.Widgets;
using Command = Frappe.Widgets.Application.Photos.ChoosePhoto.ChoosePhoto;

namespace Frappe.Widgets.Presentation.Photos.ChoosePhoto;

/// <summary>The photo a widget is given.</summary>
/// <param name="PictureId">The picture, as <c>POST /pictures</c> named it when its file was uploaded.</param>
internal sealed record ChoosePhotoRequest([property: JsonRequired] Guid PictureId)
{
    public Command ToCommand(WidgetId widgetId) => new(widgetId, new PhotoId(PictureId));
}
