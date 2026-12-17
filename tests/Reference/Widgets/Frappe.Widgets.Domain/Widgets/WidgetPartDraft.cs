namespace Frappe.Widgets.Domain.Widgets;

/// <summary>A part as it is requested, before the widget that owns it exists.</summary>
internal sealed record WidgetPartDraft(WidgetName Name, Quantity Quantity);
