using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Profiles.GetProfileText;

/// <summary>A text as it is written and what there is of it in each language, for whoever edits it.</summary>
[Permission(BusinessPermissions.View)]
internal sealed record GetProfileText(ProfileText Text) : IQuery<Result<ProfileTextResponse>>;
