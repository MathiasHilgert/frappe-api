using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.GetDescription;

[Permission("widgets.widget.view")]
internal sealed record GetDescription(WidgetId WidgetId) : IQuery<Result<DescriptionResponse>>;
