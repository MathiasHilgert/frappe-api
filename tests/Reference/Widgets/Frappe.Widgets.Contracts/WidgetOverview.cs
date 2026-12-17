namespace Frappe.Widgets.Contracts;

/// <summary>A widget as other modules see it.</summary>
public sealed record WidgetOverview(Guid Id, string Name, string Status, int Parts);
