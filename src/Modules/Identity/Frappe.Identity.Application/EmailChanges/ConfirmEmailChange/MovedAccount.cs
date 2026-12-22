using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;

/// <summary>The account has another address.</summary>
/// <param name="Previous">The one it had.</param>
/// <param name="At">When it changed. The change keeps this same moment, and other modules are told it.</param>
internal sealed record MovedAccount(Email Previous, DateTimeOffset At);
