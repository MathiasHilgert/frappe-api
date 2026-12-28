using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Logos.RefuseLogo;

/// <summary>The logo that was chosen will not be seen.</summary>
[System]
internal sealed record RefuseLogo(PictureId Picture, LogoRevision Revision, LogoRefusal Reason) : ICommand<Result>;
