using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

/// <summary>Whoever gave the code sent to that address has another password.</summary>
[System]
internal sealed record ResetPassword(Email Address, PasswordHash Hash) : ICommand<Result<SessionHolder>>;
