using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Widgets.Application.Widgets.ListWidgetsInventory;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Widgets;

/// <summary>
/// An offset query: the database reads and drops every row before the page, so it fits lists that stay small. The id
/// breaks ties: without it, rows that sort the same could change places between two pages.
/// </summary>
internal sealed class ListWidgetsInventoryQueryService(WidgetsDbContext context) : IListWidgetsInventoryQueryService
{
    public async Task<IReadOnlyList<WidgetsInventoryItem>> ListAsync(
        WidgetStatus? status,
        SortField order,
        int skip,
        int take,
        CancellationToken cancellationToken
    )
    {
        var widgets = Matching(status);
        var ordered = order switch
        {
            { Name: "name", Descending: false } => widgets.OrderBy(widget => widget.Name),
            { Name: "name" } => widgets.OrderByDescending(widget => widget.Name),
            { Name: "parts", Descending: false } => widgets.OrderBy(widget => widget.Parts.Count),
            { Name: "parts" } => widgets.OrderByDescending(widget => widget.Parts.Count),
            _ => throw new ArgumentOutOfRangeException(nameof(order), order.Name, "The list does not sort by it."),
        };
        return await ordered
            .ThenBy(widget => widget.Id)
            .Skip(skip)
            .Take(take)
            .Select(widget => new WidgetsInventoryItem(widget.Id.Value, widget.Name.Value, widget.Parts.Count))
            .ToListAsync(cancellationToken);
    }

    public Task<long> CountAsync(WidgetStatus? status, CancellationToken cancellationToken) =>
        Matching(status).LongCountAsync(cancellationToken);

    /// <summary>The one place that filters, so the total always counts what the pages show.</summary>
    private IQueryable<Widget> Matching(WidgetStatus? status) =>
        context.Widgets.AsNoTracking().Where(widget => status == null || widget.Status == status);
}
