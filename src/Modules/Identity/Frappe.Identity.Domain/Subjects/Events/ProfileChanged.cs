using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Subjects.Events;

/// <summary>Somebody changed their name or their language.</summary>
[Metric("identity.account.profile_changed")]
internal sealed record ProfileChanged(SubjectId SubjectId, DateTimeOffset At) : IDomainEvent;
