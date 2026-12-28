using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.ChoosePhoto;

/// <summary>Gives a widget a photo that was uploaded to Media, which answers when it can be seen.</summary>
[Permission("widgets.widget.photograph")]
internal sealed record ChoosePhoto(WidgetId WidgetId, PhotoId PhotoId) : ICommand<Result>;
