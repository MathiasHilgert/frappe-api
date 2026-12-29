using Frappe.Geo.Contracts;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Holidays.ListHolidaysOfLocalities;

/// <summary>Another module asks for the holidays of all its places at once.</summary>
[System]
internal sealed record ListHolidaysOfLocalities(IReadOnlyList<LocalityCode> Localities, HolidaySpan Span)
    : IQuery<Result<GeoHolidaysOfLocalities>>;
