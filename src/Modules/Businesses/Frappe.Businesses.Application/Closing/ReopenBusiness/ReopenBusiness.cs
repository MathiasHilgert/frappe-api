using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Closing.ReopenBusiness;

/// <summary>Whoever closed the business thought better of it.</summary>
[Permission(BusinessPermissions.Reopen)]
internal sealed record ReopenBusiness : ICommand<Result>;
