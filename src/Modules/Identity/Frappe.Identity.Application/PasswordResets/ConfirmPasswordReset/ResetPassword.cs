using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;

[System]
internal sealed record ResetPassword(PasswordResetId PasswordResetId, PasswordHash Hash) : ICommand<Result<SubjectId>>;
