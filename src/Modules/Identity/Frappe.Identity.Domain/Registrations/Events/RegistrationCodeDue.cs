using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Registrations.Events;

/// <summary>Whoever registered has to be sent the code.</summary>
internal sealed record RegistrationCodeDue(RegistrationId RegistrationId) : IDomainEvent;
