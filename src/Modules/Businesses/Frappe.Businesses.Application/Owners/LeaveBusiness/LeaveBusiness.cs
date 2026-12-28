using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Owners.LeaveBusiness;

/// <summary>An owner goes on their own, also from a business that is closing or suspended.</summary>
[Permission(BusinessPermissions.Leave)]
internal sealed record LeaveBusiness : ICommand<Result>;
