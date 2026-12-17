using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.ListWidgets;

internal interface IListWidgetsQueryService
{
    /// <summary>At most <paramref name="take"/> widgets in creation order, starting after <paramref name="after"/>.</summary>
    Task<IReadOnlyList<WidgetSummary>> ListAsync(
        WidgetStatus? status,
        Guid? after,
        bool newestFirst,
        int take,
        CancellationToken cancellationToken
    );
}
