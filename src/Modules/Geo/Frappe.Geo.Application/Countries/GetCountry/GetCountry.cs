using Frappe.Geo.Domain.Countries;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Countries.GetCountry;

/// <summary>One country with what a business needs to set itself up there. Anyone reads it.</summary>
[Public]
internal sealed record GetCountry(CountryCode Code) : IQuery<Result<CountryDetails>>;
