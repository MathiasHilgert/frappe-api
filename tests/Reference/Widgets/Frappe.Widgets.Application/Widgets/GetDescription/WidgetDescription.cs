using Frappe.Platform.Domain;

namespace Frappe.Widgets.Application.Widgets.GetDescription;

/// <summary>What a widget is for, as it is stored: none when nobody has said it.</summary>
internal sealed record WidgetDescription(TranslatedText? Text, long Version);
