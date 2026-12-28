using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Profiles.Events;

/// <summary>An owner changed what the business says of itself. What a machine translates of it is no change.</summary>
internal sealed record ProfileChanged(BusinessId BusinessId, DateTimeOffset ChangedAt) : IDomainEvent;
