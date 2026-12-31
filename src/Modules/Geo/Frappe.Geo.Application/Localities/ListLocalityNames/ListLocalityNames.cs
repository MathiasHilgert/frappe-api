using Frappe.Geo.Domain.Localities;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Geo.Application.Localities.ListLocalityNames;

/// <summary>Another module shows some places it keeps the codes of.</summary>
[System]
internal sealed record ListLocalityNames(IReadOnlyList<LocalityCode> Codes) : IQuery<Result<LocalityNames>>;
