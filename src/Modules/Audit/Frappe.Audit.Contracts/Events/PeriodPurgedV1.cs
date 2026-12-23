using Frappe.Platform.Contracts;

namespace Frappe.Audit.Contracts.Events;

/// <summary>A period of the audit was over by its settings, and is gone for every tenant.</summary>
/// <param name="Kind">Of what: <c>activity</c>, <c>access</c>, <c>address</c> or <c>device</c>.</param>
/// <param name="Starts">Its first day: of a week for addresses, of a month for the rest.</param>
/// <param name="Entries">How many it held.</param>
/// <param name="PurgedAt">When.</param>
[Event("audit.period.purged", IsGlobal = true)]
public sealed record PeriodPurgedV1(string Kind, DateOnly Starts, long Entries, DateTimeOffset PurgedAt)
    : IIntegrationEvent;
