using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Localities.ListLocalities;

/// <summary>
/// The cities and towns of a country in name order, optionally those of one division, at any level, or whose name
/// holds a text. Anyone reads them.
/// </summary>
[Public]
internal sealed record ListLocalities(CountryCode Country, DivisionCode? Division, string? Search, OffsetRequest Page)
    : IQuery<Result<OffsetPage<LocalitySummary>>>;
