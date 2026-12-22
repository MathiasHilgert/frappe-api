using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Subjects.Events;

/// <summary>Somebody chose another password with the code of a mail.</summary>
[Metric("identity.account.password_recovered")]
internal sealed record PasswordRecovered(SubjectId SubjectId, DateTimeOffset At) : IDomainEvent;
