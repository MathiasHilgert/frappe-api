using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.ListWidgetsInventory;

/// <summary>A numbered list, for a table that jumps between pages. A list that is only scrolled copies ListWidgets.</summary>
[Permission("widgets.widget.view")]
internal sealed record ListWidgetsInventory(WidgetStatus? Status, OffsetRequest Page, SortField Order)
    : IQuery<Result<OffsetPage<WidgetsInventoryItem>>>;
