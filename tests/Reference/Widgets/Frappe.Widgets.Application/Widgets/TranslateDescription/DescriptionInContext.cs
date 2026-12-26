using Frappe.Platform.Domain;
using Frappe.Translations.Contracts;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Application.Widgets.TranslateDescription;

/// <summary>A description, with what a translator has to know of it.</summary>
/// <param name="Text">The description.</param>
/// <param name="Widget">What the widget is called, which is what a person reads next to it.</param>
internal sealed record DescriptionInContext(TranslatedText Text, WidgetName Widget)
{
    public const string Key = "description";

    public TextToTranslate ToTranslate() =>
        new(Key, Text.Original.Value, "What a widget is for", [$"Widget: {Widget.Value}"]);
}
