using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Blobs;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.RequestPhotoUpload;

[Permission("widgets.widget.photograph")]
[Requires<IBlobStore>]
internal sealed record RequestPhotoUpload(WidgetId WidgetId, PhotoFormat Format)
    : ICommand<Result<PhotoUploadResponse>>;
