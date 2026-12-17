using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.ListWidgetsInventory;

internal interface IListWidgetsInventoryQueryService
{
    /// <summary>At most <paramref name="take"/> widgets in <paramref name="order"/>, after the first <paramref name="skip"/>.</summary>
    Task<IReadOnlyList<WidgetsInventoryItem>> ListAsync(
        WidgetStatus? status,
        SortField order,
        int skip,
        int take,
        CancellationToken cancellationToken
    );

    /// <summary>How many widgets the same filter matches, on every page.</summary>
    Task<long> CountAsync(WidgetStatus? status, CancellationToken cancellationToken);
}
