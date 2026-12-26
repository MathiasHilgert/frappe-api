using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.GetWidgetLabel;

/// <summary>The one place that says how a label is cached: who reads it and who changes it must agree on the key.</summary>
internal static class WidgetLabelCache
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    public static CacheKey KeyOf(CacheKeys keys, WidgetId widgetId) =>
        keys.ForReader("widgets.label", widgetId.Value.ToString("D"));
}
