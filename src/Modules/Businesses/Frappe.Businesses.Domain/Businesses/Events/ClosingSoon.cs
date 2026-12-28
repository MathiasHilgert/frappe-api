using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

/// <summary>A business that was closed has a week left to be opened again.</summary>
internal sealed record ClosingSoon(BusinessId BusinessId, DateTimeOffset ClosesOn, DateTimeOffset RemindedAt)
    : IDomainEvent;
