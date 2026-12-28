using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Owners.ListOwners;

/// <summary>Who owns the business. Every owner sees the name and the address of the others.</summary>
[Permission(BusinessPermissions.ViewOwners)]
internal sealed record ListOwners : IQuery<Result<BusinessOwners>>;
