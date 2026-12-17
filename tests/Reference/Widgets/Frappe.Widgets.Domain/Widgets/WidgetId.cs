using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Widgets;

internal readonly record struct WidgetId(Guid Value) : IValueObject<Guid>, IParsable<WidgetId>
{
    public static WidgetId New() => new(Guid.CreateVersion7());

    public static WidgetId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out WidgetId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new WidgetId(value);
        return parsed;
    }
}
