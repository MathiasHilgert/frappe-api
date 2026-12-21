using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Subjects.Events;

/// <summary>Somebody who was signed in chose another password. Its owner is told, in case it was not them.</summary>
internal sealed record PasswordChanged(SubjectId SubjectId) : IDomainEvent;
