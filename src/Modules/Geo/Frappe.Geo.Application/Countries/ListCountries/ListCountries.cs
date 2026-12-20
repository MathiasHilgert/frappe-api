using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Paging;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Countries.ListCountries;

/// <summary>The countries the platform works in. The catalogue is the same for everyone, so anyone reads it.</summary>
[Public]
internal sealed record ListCountries(OffsetRequest Page) : IQuery<Result<OffsetPage<CountrySummary>>>;
