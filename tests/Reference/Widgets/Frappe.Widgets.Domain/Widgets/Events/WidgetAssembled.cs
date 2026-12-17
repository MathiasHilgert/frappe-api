using Frappe.Platform.Domain;

namespace Frappe.Widgets.Domain.Widgets.Events;

[Metric("widgets.widget.assembled", Labels = [nameof(Size)])]
internal sealed record WidgetAssembled(
    WidgetId WidgetId,
    WidgetName Name,
    IReadOnlyList<WidgetPartDraft> Parts,
    DateTimeOffset AssembledAt
) : IDomainEvent
{
    /// <summary>How many widgets have more than one part: a bounded label, where the count itself is not.</summary>
    public WidgetSize Size => Parts.Count > 1 ? WidgetSize.Compound : WidgetSize.Simple;
}
