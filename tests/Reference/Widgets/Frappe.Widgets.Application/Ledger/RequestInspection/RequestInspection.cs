using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Ledger.RequestInspection;

[Permission("widgets.widget.inspect")]
internal sealed record RequestInspection(WidgetId WidgetId, bool ThenArchive = false) : ICommand<Result>;
