using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Audit.Application.Retention.KeepPeriods;

/// <summary>Makes room for the months to come, and ends what is over.</summary>
/// <param name="AsOf">The tick that asked, never the current time: repeating it gives the same result.</param>
[System]
internal sealed record KeepPeriods(DateTimeOffset AsOf) : ICommand<Result>;
