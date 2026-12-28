using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Owners.RemoveOwner;

/// <summary>The primary owner takes another one out, so they are asked who they are again.</summary>
[Permission(BusinessPermissions.RemoveOwners), StepUp]
internal sealed record RemoveOwner(PersonId PersonId) : ICommand<Result>;
