using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Ports;

/// <summary>
/// What is kept of the password of a subject, and which one of theirs it is; nothing of either when they have none, as
/// after their account is given back.
/// </summary>
internal sealed record KeptPassword(SubjectId SubjectId, PasswordHash? Hash, DateTimeOffset? ChangedAt);
