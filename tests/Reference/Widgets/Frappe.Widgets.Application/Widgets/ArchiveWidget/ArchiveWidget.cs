using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.ArchiveWidget;

[Permission("widgets.widget.archive")]
internal sealed record ArchiveWidget(WidgetId WidgetId) : ICommand<Result>;
