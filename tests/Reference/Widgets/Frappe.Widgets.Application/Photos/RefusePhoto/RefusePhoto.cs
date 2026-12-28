using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.RefusePhoto;

/// <summary>The photo that was chosen will not be seen.</summary>
[System]
internal sealed record RefusePhoto(WidgetId WidgetId, PhotoId PhotoId, PhotoRevision Revision) : ICommand<Result>;
