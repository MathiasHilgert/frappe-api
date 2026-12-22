using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

/// <summary>
/// The reset is used, and no other one of its address counts any more. The person is held by then, so of two given at
/// once the second one finds itself closed.
/// </summary>
[System]
internal sealed record UsePasswordReset(PasswordResetId PasswordResetId, Email Address) : ICommand<Result>;
