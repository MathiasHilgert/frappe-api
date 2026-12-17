using Frappe.Widgets.Application.Widgets.ListWidgets;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Widgets;

/// <summary>
/// A keyset query: ids are UUIDv7, so the id order is the creation order and "after this id" is one index seek.
/// Row-level security scopes it to the tenant of the unit of work.
/// </summary>
internal sealed class ListWidgetsQueryService(WidgetsDbContext context) : IListWidgetsQueryService
{
    public async Task<IReadOnlyList<WidgetSummary>> ListAsync(
        WidgetStatus? status,
        Guid? after,
        bool newestFirst,
        int take,
        CancellationToken cancellationToken
    )
    {
        var state = status switch
        {
            WidgetStatus.Active => "active",
            WidgetStatus.Archived => "archived",
            _ => null,
        };
        IQueryable<Row> rows;
        if (newestFirst)
        {
            rows = context.Database.SqlQuery<Row>(
                $"""
                SELECT id, name, status FROM widgets.widgets
                WHERE ({state}::text IS NULL OR status = {state}) AND ({after}::uuid IS NULL OR id < {after})
                ORDER BY id DESC LIMIT {take}
                """
            );
        }
        else
        {
            rows = context.Database.SqlQuery<Row>(
                $"""
                SELECT id, name, status FROM widgets.widgets
                WHERE ({state}::text IS NULL OR status = {state}) AND ({after}::uuid IS NULL OR id > {after})
                ORDER BY id LIMIT {take}
                """
            );
        }

        return await rows.Select(row => new WidgetSummary(row.Id, row.Name, row.Status)).ToListAsync(cancellationToken);
    }

    private sealed class Row
    {
        public Guid Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;
    }
}
