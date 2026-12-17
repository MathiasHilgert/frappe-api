using Frappe.Geo.Domain.Countries;
using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Localities.GetLocality;

/// <summary>
/// One city or town by its code, with the division and the time zone it is in. Anyone reads it. With a country, a
/// locality of another country is not found; without one the code alone decides, which is how a module that stored
/// it asks.
/// </summary>
[Public]
internal sealed record GetLocality(CountryCode? Country, LocalityCode Code) : IQuery<Result<LocalityDetails>>;
