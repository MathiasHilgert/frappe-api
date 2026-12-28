using Frappe.Platform.Application.Abstractions.Features;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Photos;

internal static class WidgetPhotos
{
    public static readonly FeatureFlag Feature = new("widgets.widget-photos");

    private const string Use = "widgets.photo:";

    /// <summary>What a picture is for, in the words that Media gives back: which widget has it.</summary>
    public static string UseOf(WidgetId widget) => $"{Use}{widget.Value:D}";

    /// <summary>The widget that has a picture; none when it is of something else, or of another module.</summary>
    public static WidgetId? WidgetOf(string use)
    {
        ArgumentNullException.ThrowIfNull(use);
        return use.StartsWith(Use, StringComparison.Ordinal) && Guid.TryParse(use.AsSpan(Use.Length), out var widget)
            ? new WidgetId(widget)
            : null;
    }
}
