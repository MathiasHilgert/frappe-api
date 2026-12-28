using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Support.RecoverBusiness;

/// <summary>Support brings back the business of the work, whose days to be opened again ended.</summary>
[System]
internal sealed record RecoverBusiness : ICommand<Result>;
