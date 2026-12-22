using Frappe.Identity.Application.Codes;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

/// <summary>Counts a try, and says which code of the reset is being tried.</summary>
[System]
internal sealed record CountPasswordResetTry(PasswordResetId PasswordResetId) : ICommand<Result<CountedTry>>;
