using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;
using Command = Frappe.Widgets.Application.Widgets.DescribeWidget.DescribeWidget;

namespace Frappe.Widgets.Presentation.Widgets.DescribeWidget;

/// <summary>Replaces what the widget says it is for. What people translated of it is kept.</summary>
/// <param name="Language">The language it is written in: <c>es-AR</c>.</param>
/// <param name="Text">What it is for.</param>
/// <param name="Mode">How it gets its translations: <c>automatic</c>, <c>manual</c> or <c>original</c>.</param>
internal sealed record DescribeWidgetRequest(string Language, string Text, string Mode)
{
    public Result<Command> ToCommand(WidgetId widgetId)
    {
        var v = new RequestValidator();
        var language = v.Field("language", Locale.Create(Language));
        var text = v.Field("text", TranslatableText.Create(Text));
        var mode = v.Choice<TranslationMode>("mode", Mode);
        return v.Build(() => new Command(widgetId, TranslatedText.Write(language, text, mode!.Value)));
    }
}
