using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Divisions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Divisions.GetDivision;

/// <summary>
/// One division by its code, with the time zone it is in. Anyone reads it. With a country, a division of another
/// country is not found; without one the code alone decides, which is how a module that stored it asks.
/// </summary>
[Public]
internal sealed record GetDivision(CountryCode? Country, DivisionCode Code) : IQuery<Result<DivisionDetails>>;
