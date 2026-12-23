using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

/// <summary>Whose password a reset would change.</summary>
/// <param name="SubjectId">None when its address has no account.</param>
internal sealed record ResetTarget(SubjectId? SubjectId);
