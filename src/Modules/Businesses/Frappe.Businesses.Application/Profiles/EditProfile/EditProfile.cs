using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.EditProfile;

/// <summary>Changes what the business says of itself, all at once and only what is said.</summary>
[Permission(BusinessPermissions.Edit)]
internal sealed record EditProfile(ProfileChanges Changes) : ICommand<Result>;
