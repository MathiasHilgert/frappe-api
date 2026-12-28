using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

/// <summary>Support undid a transfer that whoever handed it over never made.</summary>
internal sealed record OwnershipGivenBack(
    BusinessId BusinessId,
    PersonId PreviousOwnerId,
    PersonId PrimaryOwnerId,
    DateTimeOffset GivenBackAt
) : IDomainEvent;
