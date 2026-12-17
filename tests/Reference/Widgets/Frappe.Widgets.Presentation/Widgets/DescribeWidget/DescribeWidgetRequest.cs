using Frappe.Platform.Domain;
using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;
using Command = Frappe.Widgets.Application.Widgets.DescribeWidget.DescribeWidget;

namespace Frappe.Widgets.Presentation.Widgets.DescribeWidget;

/// <summary>Replaces what the widget says it is for, in every language at once.</summary>
/// <param name="Description">The text by language: <c>{ "en": "Turns", "es": "Gira" }</c>.</param>
internal sealed record DescribeWidgetRequest(IReadOnlyDictionary<string, string> Description)
{
    public Result<Command> ToCommand(WidgetId widgetId)
    {
        var v = new RequestValidator();
        var description = v.Field("description", LocalizedText.Create(Description));
        return v.Build(() => new Command(widgetId, description));
    }
}
