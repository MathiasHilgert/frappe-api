using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

/// <summary>Support took out somebody who came in while the primary owner did not have their account.</summary>
internal sealed record OwnerExpelled(BusinessId BusinessId, PersonId PersonId, DateTimeOffset ExpelledAt)
    : IDomainEvent;
