using Frappe.Platform.Contracts;

namespace Frappe.Businesses.Contracts.Events;

/// <summary>A business was closed: its owners only look, and what it shows to others is taken down. It may be opened again.</summary>
/// <param name="BusinessId">The business, which is the tenant.</param>
/// <param name="ClosedAt">When.</param>
/// <param name="ClosesOn">When it is archived, unless it is opened again before.</param>
[Event("businesses.business.closed")]
public sealed record BusinessClosedV1(Guid BusinessId, DateTimeOffset ClosedAt, DateTimeOffset ClosesOn)
    : IIntegrationEvent;
