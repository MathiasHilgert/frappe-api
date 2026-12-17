using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Widgets;

internal readonly record struct WidgetPartId(Guid Value) : IValueObject<Guid>
{
    public static WidgetPartId New() => new(Guid.CreateVersion7());
}
