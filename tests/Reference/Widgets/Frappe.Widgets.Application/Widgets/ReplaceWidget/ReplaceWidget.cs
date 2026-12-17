using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.ReplaceWidget;

[Permission("widgets.widget.replace")]
internal sealed record ReplaceWidget(WidgetId Replaced, WidgetName Name, IReadOnlyList<WidgetPartDraft> Parts)
    : ICommand<Result<WidgetId>>;
