using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.ListWidgets;

[Permission("widgets.widget.view")]
internal sealed record ListWidgets(WidgetStatus? Status, PageRequest Page, bool NewestFirst)
    : IQuery<Result<CursorPage<WidgetSummary>>>;
