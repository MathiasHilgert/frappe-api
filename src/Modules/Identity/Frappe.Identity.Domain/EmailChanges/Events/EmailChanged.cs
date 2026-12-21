using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.EmailChanges.Events;

/// <summary>An account has another address. The one it had is told, in case it was not its owner.</summary>
internal sealed record EmailChanged(EmailChangeId EmailChangeId) : IDomainEvent;
