namespace Frappe.Widgets.Application.Widgets.GetWidgetLabel;

/// <summary>What a person reads about a widget, in their language. It carries no version: it can be a copy.</summary>
/// <param name="Id">The widget.</param>
/// <param name="Name">What it is called.</param>
/// <param name="Description">What it is for; none when nobody said it.</param>
/// <param name="Language">The language the description is in, which is not always the one of whoever reads it.</param>
internal sealed record WidgetLabelResponse(Guid Id, string Name, string? Description, string? Language);
