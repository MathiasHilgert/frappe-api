using Frappe.Businesses.Domain.Profiles;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Logos.ShowLogo;

/// <summary>The logo that was chosen can be seen from now on, and goes in the mails.</summary>
[System]
internal sealed record ShowLogo(ReadyLogo Logo, LogoRevision Revision) : ICommand<Result>;
