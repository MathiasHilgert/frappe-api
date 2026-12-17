using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Ledger.InspectWidget;

[System]
internal sealed record InspectWidget(WidgetId WidgetId) : ICommand<Result>;
