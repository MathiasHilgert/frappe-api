using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

/// <summary>The days to open it again ended. What it has is kept, and nobody enters.</summary>
internal sealed record BusinessArchived(BusinessId BusinessId, DateTimeOffset ArchivedAt) : IDomainEvent;
