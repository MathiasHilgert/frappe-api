using Frappe.Platform.Http;
using Frappe.Platform.Primitives;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Presentation.Widgets.AssembleWidget;

internal sealed record AssembleWidgetRequest(
    [property: MapsTo<WidgetName>] string Name,
    IReadOnlyList<WidgetPartRequest> Parts
)
{
    public Result<Application.Widgets.AssembleWidget.AssembleWidget> ToCommand()
    {
        var v = new RequestValidator();
        var name = v.Field("name", WidgetName.Create(Name));
        var parts = v.Each("parts", Parts, (part, item) => part.ToDraft(item));
        return v.Build(() => new Application.Widgets.AssembleWidget.AssembleWidget(name, parts));
    }
}
