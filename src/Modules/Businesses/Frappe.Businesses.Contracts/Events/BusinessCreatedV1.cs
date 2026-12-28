using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts.Events;

/// <summary>Somebody created a business. A fact: every one of them is processed.</summary>
/// <param name="BusinessId">The business, which is the tenant.</param>
/// <param name="PrimaryOwnerId">The account of whoever created it.</param>
/// <param name="CreatedAt">When.</param>
[Event("businesses.business.created")]
public sealed record BusinessCreatedV1(Guid BusinessId, Guid PrimaryOwnerId, DateTimeOffset CreatedAt)
    : IIntegrationEvent;
