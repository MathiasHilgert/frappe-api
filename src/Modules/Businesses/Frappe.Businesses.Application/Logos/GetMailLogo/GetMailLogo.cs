using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Logos.GetMailLogo;

/// <summary>Another module writes to the owners of the business of the work, with its logo.</summary>
[System]
internal sealed record GetMailLogo : IQuery<Result<KeptMailLogo>>;
