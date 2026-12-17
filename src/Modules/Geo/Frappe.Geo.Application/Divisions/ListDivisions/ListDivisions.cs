using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Divisions.ListDivisions;

/// <summary>
/// The divisions of a country in name order, optionally of one level, below one division, or whose name holds a
/// text. Anyone reads them.
/// </summary>
[Public]
internal sealed record ListDivisions(
    CountryCode Country,
    string? Kind,
    DivisionCode? Parent,
    string? Search,
    OffsetRequest Page
) : IQuery<Result<OffsetPage<DivisionSummary>>>;
