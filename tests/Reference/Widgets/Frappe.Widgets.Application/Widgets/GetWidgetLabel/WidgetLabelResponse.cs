namespace Frappe.Widgets.Application.Widgets.GetWidgetLabel;

/// <summary>What a person reads about a widget, in their language. It carries no version: it can be a copy.</summary>
internal sealed record WidgetLabelResponse(Guid Id, string Name, string? Description);
