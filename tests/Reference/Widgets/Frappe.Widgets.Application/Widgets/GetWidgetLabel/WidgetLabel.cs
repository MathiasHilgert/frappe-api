using Frappe.Platform.Domain;

namespace Frappe.Widgets.Application.Widgets.GetWidgetLabel;

/// <summary>A widget's label in every language, as it is stored.</summary>
internal sealed record WidgetLabel(string Name, TranslatedText? Description);
