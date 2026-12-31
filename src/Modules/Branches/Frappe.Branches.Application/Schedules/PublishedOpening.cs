using Frappe.Branches.Contracts;
using Frappe.Branches.Domain.Openings;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Schedules;

/// <summary>Turns whether something is open into the plain values that leave the module.</summary>
internal static class PublishedOpening
{
    public static OpeningFacts Of(Openness opening)
    {
        ArgumentNullException.ThrowIfNull(opening);
        return new OpeningFacts(
            opening.IsOpen,
            opening.AcceptsOrders,
            opening.OpenUntil,
            opening.OrdersUntil,
            opening.OpensAt,
            CodeOf(opening.DecidedBy)
        );
    }

    private static string CodeOf(OpeningLayer layer) =>
        layer switch
        {
            OpeningLayer.Business => "business",
            OpeningLayer.Life => "life",
            OpeningLayer.NotOffered => "not_offered",
            OpeningLayer.Live => "live",
            OpeningLayer.Date => "date",
            OpeningLayer.Period => "period",
            OpeningLayer.Week => "week",
            OpeningLayer.Stop => "stop",
            _ => throw new ArgumentOutOfRangeException(nameof(layer), layer, "It has no code."),
        };
}
