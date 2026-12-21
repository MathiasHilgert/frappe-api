using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.EmailChanges.Events;

/// <summary>The new address has to be sent the code that proves it.</summary>
internal sealed record EmailChangeCodeDue(EmailChangeId EmailChangeId) : IDomainEvent;
