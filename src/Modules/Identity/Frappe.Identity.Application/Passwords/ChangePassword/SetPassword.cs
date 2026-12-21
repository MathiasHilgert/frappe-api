using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Passwords.ChangePassword;

/// <summary>Changes the password and says from when no other session counts.</summary>
[System]
internal sealed record SetPassword(SubjectId SubjectId, PasswordHash Hash) : ICommand<Result<DateTimeOffset>>;
