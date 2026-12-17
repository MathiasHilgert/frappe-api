using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Ports;

internal interface IWidgetRepository
{
    Task<Widget?> GetAsync(WidgetId id, CancellationToken cancellationToken);

    Task<Widget?> FindByContactAsync(ContactEmail contact, CancellationToken cancellationToken);

    Task<bool> HasWidgetNamedAsync(WidgetName name, CancellationToken cancellationToken);

    /// <summary>Active widgets that last changed before a moment, oldest first.</summary>
    Task<IReadOnlyList<Widget>> ListUntouchedSinceAsync(
        DateTimeOffset before,
        int limit,
        CancellationToken cancellationToken
    );

    void Add(Widget widget);
}
