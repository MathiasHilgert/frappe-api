using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;
using Command = Frappe.Widgets.Application.Widgets.WriteTranslation.WriteTranslation;

namespace Frappe.Widgets.Presentation.Widgets.WriteTranslation;

/// <summary>Writes the description of a widget in another language. No machine replaces it.</summary>
/// <param name="Text">What it is for, in that language.</param>
internal sealed record WriteTranslationRequest(string Text)
{
    public Result<Command> ToCommand(WidgetId widgetId, string language)
    {
        var v = new RequestValidator();
        var to = v.Field("language", Locale.Create(language));
        var text = v.Field("text", TranslatableText.Create(Text));
        return v.Build(() => new Command(widgetId, to, text));
    }
}
