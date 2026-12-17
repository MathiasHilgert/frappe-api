using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.GetWidgetLabel;

[Permission("widgets.widget.view")]
internal sealed record GetWidgetLabel(WidgetId WidgetId) : IQuery<Result<WidgetLabelResponse>>;
