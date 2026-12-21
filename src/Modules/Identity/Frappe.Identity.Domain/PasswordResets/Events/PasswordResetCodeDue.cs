using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.PasswordResets.Events;

/// <summary>Whoever forgot their password has to be sent the code, if the address has an account.</summary>
internal sealed record PasswordResetCodeDue(PasswordResetId PasswordResetId) : IDomainEvent;
