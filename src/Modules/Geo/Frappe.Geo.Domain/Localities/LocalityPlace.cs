using Frappe.Geo.Domain.Divisions;

namespace Frappe.Geo.Domain.Localities;

/// <summary>What a reviewed file says about a locality, besides its code.</summary>
internal sealed record LocalityPlace(
    string Name,
    DivisionCode Division,
    DivisionCode? Government,
    string TimeZone,
    LocalityCode? PartOf,
    MapPoint? Centre
);
