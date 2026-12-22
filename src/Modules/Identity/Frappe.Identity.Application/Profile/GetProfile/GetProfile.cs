using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Profile.GetProfile;

/// <summary>Who is signed in.</summary>
[Self]
internal sealed record GetProfile : IQuery<Result<ProfileResponse>>;
