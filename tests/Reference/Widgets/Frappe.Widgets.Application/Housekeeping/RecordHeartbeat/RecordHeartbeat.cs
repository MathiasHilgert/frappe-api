using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Widgets.Application.Housekeeping.RecordHeartbeat;

/// <summary>Says that the module's clock is running. It has no tenant and reads no business data.</summary>
[System]
internal sealed record RecordHeartbeat(DateTimeOffset At) : ICommand<Result>;
