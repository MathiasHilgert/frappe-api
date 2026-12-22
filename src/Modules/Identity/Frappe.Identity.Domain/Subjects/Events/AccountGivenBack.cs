using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Subjects.Events;

/// <summary>An account that somebody else had is its owner's again.</summary>
[Metric("identity.account.given_back")]
internal sealed record AccountGivenBack(SubjectId SubjectId, DateTimeOffset TakenAt, DateTimeOffset At) : IDomainEvent;
