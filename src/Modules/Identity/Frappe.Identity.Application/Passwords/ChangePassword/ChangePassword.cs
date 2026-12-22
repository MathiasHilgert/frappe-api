using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Passwords.ChangePassword;

/// <summary>
/// Whoever is signed in chooses another password. The one they had is asked for apart, a moment before: a session left
/// open is not enough.
/// </summary>
[Self, StepUp]
internal sealed record ChangePassword(NewPassword Password) : ICommand<Result>;
