using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.ShowPhoto;

/// <summary>The photo that was chosen can be seen from now on.</summary>
[System]
internal sealed record ShowPhoto(WidgetId WidgetId, WidgetPhoto Photo, PhotoRevision Revision) : ICommand<Result>;
