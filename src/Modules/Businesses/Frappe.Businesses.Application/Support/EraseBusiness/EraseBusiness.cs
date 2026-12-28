using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.EraseBusiness;

/// <summary>Somebody asked for everything that is kept of the business of the work to be deleted. It does not come back.</summary>
[System]
internal sealed record EraseBusiness : ICommand<Result>;
