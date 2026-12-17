using Frappe.Platform.Persistence;
using Frappe.Widgets.Application.Ports;
using Frappe.Widgets.Domain.Widgets;
using Microsoft.EntityFrameworkCore;

namespace Frappe.Widgets.Infrastructure.Persistence.Widgets;

internal sealed class WidgetRepository(WidgetsDbContext context, IPersonalLookup lookup) : IWidgetRepository
{
    public Task<Widget?> GetAsync(WidgetId id, CancellationToken cancellationToken) =>
        context.Widgets.FirstOrDefaultAsync(widget => widget.Id == id, cancellationToken);

    public Task<Widget?> FindByContactAsync(ContactEmail contact, CancellationToken cancellationToken)
    {
        var hash = lookup.Hash(contact.Value);
        return context.Widgets.FirstOrDefaultAsync(
            widget => EF.Property<byte[]>(widget, PersonalColumns.Lookup(nameof(Widget.Contact))) == hash,
            cancellationToken
        );
    }

    public Task<bool> HasWidgetNamedAsync(WidgetName name, CancellationToken cancellationToken) =>
        context.Widgets.AnyAsync(widget => widget.Name == name, cancellationToken);

    public async Task<IReadOnlyList<Widget>> ListUntouchedSinceAsync(
        DateTimeOffset before,
        int limit,
        CancellationToken cancellationToken
    ) =>
        await context
            .Widgets.Where(widget =>
                widget.Status == WidgetStatus.Active
                && EF.Property<DateTimeOffset>(widget, AuditColumns.ModifiedAt) < before
            )
            .OrderBy(widget => EF.Property<DateTimeOffset>(widget, AuditColumns.ModifiedAt))
            .Take(limit)
            .ToListAsync(cancellationToken);

    public void Add(Widget widget) => context.Widgets.Add(widget);
}
