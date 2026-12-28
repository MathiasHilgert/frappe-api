using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Businesses.GetBusiness;

/// <summary>The business of the route, whole: its state, what the caller may do in it and its profile.</summary>
[Permission(BusinessPermissions.View)]
internal sealed record GetBusiness : IQuery<Result<BusinessResponse>>;
