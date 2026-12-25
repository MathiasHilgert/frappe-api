using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Translations.Application.Requests.WakeRequests;

/// <summary>
/// Wakes the requests that were due a while ago. A request waits for a message, and one that could not be handled for too
/// long, as when the database was down, is given up: nothing else would ever look at the request again.
/// </summary>
/// <param name="AsOf">The tick that asked.</param>
[System]
internal sealed record WakeRequests(DateTimeOffset AsOf) : ICommand<Result>;
