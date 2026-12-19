namespace Frappe.Geo.Domain.Divisions;

/// <summary>What a reviewed file says about a division, besides its code.</summary>
internal sealed record DivisionPlace(string Kind, string Name, DivisionCode? Parent, string TimeZone);
