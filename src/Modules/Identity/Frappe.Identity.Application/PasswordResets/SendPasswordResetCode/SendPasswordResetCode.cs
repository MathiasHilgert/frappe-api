using Frappe.Identity.Domain.PasswordResets;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.SendPasswordResetCode;

/// <summary>The mail did not arrive, or its code is no longer good.</summary>
[Public]
internal sealed record SendPasswordResetCode(PasswordResetId PasswordResetId) : ICommand<Result<PasswordResetResponse>>;
