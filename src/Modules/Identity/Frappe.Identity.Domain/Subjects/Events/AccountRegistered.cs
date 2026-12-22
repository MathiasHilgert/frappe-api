using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Subjects.Events;

/// <summary>Somebody proved an address and has an account.</summary>
[Metric("identity.account.registered")]
internal sealed record AccountRegistered(SubjectId SubjectId, DateTimeOffset At) : IDomainEvent;
