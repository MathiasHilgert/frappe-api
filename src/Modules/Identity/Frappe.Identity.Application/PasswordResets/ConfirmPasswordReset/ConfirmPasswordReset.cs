using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

/// <summary>Somebody gives the code of the mail and chooses another password.</summary>
[Public]
internal sealed record ConfirmPasswordReset(
    PasswordResetId PasswordResetId,
    OneTimeCode Code,
    NewPassword Password,
    DeviceName? Device
) : ICommand<Result<SessionResponse>>;
