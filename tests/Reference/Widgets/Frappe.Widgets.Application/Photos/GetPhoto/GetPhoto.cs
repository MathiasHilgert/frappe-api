using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Blobs;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos.GetPhoto;

/// <summary>Whoever asks for a photo leaves an entry in the audit, or gets none.</summary>
[Permission("widgets.widget.view")]
[Requires<IBlobStore>]
[Audited]
internal sealed record GetPhoto(WidgetId WidgetId) : IQuery<Result<PhotoResponse>>;
