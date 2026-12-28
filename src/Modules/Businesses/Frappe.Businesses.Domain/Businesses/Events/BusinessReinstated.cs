using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

/// <summary>Whoever runs the platform lifted the suspension. It may still be closed.</summary>
internal sealed record BusinessReinstated(BusinessId BusinessId, DateTimeOffset ReinstatedAt) : IDomainEvent;
