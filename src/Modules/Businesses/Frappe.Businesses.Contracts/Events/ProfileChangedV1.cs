using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts.Events;

/// <summary>An owner changed what the business says of itself. A fact: every one of them is processed.</summary>
/// <param name="BusinessId">The business, which is the tenant.</param>
/// <param name="ChangedAt">When.</param>
[Event("businesses.business.profile_changed")]
public sealed record ProfileChangedV1(Guid BusinessId, DateTimeOffset ChangedAt) : IIntegrationEvent;
