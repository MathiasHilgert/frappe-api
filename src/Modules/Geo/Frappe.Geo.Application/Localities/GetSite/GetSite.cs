using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Localities.GetSite;

/// <summary>Another module puts something in a locality, and takes from it only what follows from being there.</summary>
[System]
internal sealed record GetSite(LocalityCode Locality) : IQuery<Result<Site>>;
