using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.RequestPasswordReset;

/// <summary>Somebody forgot the password of an address.</summary>
[Public]
internal sealed record RequestPasswordReset(Email Email) : ICommand<Result<PasswordResetResponse>>;
