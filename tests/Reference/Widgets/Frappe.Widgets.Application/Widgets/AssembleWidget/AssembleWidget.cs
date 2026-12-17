using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.AssembleWidget;

[Permission("widgets.widget.assemble"), Slo(Availability = 99.9, LatencyP95Ms = 300)]
internal sealed record AssembleWidget(WidgetName Name, IReadOnlyList<WidgetPartDraft> Parts)
    : ICommand<Result<WidgetId>>;
