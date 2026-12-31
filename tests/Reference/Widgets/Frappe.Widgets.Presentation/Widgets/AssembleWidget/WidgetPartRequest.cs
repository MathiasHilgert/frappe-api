using System.Text.Json.Serialization;
using Frappe.Platform.Http;
using Frappe.Widgets.Domain.Widgets;

namespace Frappe.Widgets.Presentation.Widgets.AssembleWidget;

internal sealed record WidgetPartRequest(
    [property: MapsTo<WidgetName>] string Name,
    [property: MapsTo<Quantity>] [property: JsonRequired] int Quantity
)
{
    public WidgetPartDraft ToDraft(RequestValidator v)
    {
        var name = v.Field("name", WidgetName.Create(Name));
        var quantity = v.Field("quantity", Domain.Widgets.Quantity.Create(Quantity));
        return new WidgetPartDraft(name, quantity);
    }
}
