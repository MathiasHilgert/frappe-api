using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Subjects.Events;

/// <summary>An account has another address.</summary>
[Metric("identity.account.email_changed")]
internal sealed record AccountMoved(SubjectId SubjectId, DateTimeOffset At) : IDomainEvent;
