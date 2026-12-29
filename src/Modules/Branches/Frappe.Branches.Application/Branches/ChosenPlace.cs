using Frappe.Branches.Domain.Places;
using Frappe.Branches.Domain.Timetables;

namespace Frappe.Branches.Application.Branches;

/// <summary>A city, and what a branch takes from it.</summary>
internal sealed record ChosenPlace(
    NamedLocality Locality,
    CountryCode Country,
    CurrencyCode Currency,
    LocalZone Zone,
    MapPoint? Centre
);
