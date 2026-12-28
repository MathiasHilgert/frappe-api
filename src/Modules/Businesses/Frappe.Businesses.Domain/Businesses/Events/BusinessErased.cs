using Frappe.Platform.Domain;

namespace Frappe.Businesses.Domain.Businesses.Events;

/// <summary>What was kept of it is being deleted, in every module. Nobody owns it any more.</summary>
internal sealed record BusinessErased(BusinessId BusinessId, DateTimeOffset ErasedAt) : IDomainEvent;
