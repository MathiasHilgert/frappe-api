using Frappe.Platform.Application.Abstractions;

namespace Frappe.Widgets.Application.Widgets.GetWidget;

internal sealed record WidgetResponse(
    Guid Id,
    string Name,
    string Status,
    string Calibration,
    long Version,
    IReadOnlyList<WidgetResponse.Part> Parts
) : IVersioned
{
    internal sealed record Part(Guid Id, string Name, int Quantity);
}
