using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Blobs;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.GetPhoto;

[Permission("widgets.widget.view")]
[Requires<IBlobStore>]
internal sealed record GetPhoto(WidgetId WidgetId) : IQuery<Result<PhotoResponse>>;
