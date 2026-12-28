using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Businesses.Application.Housekeeping.FindBusinessesToSettle;

/// <summary>Tells each business that something of it is due by now: it does its part inside, with its audit and its events.</summary>
[System]
internal sealed record FindBusinessesToSettle(DateTimeOffset AsOf) : ICommand<Result>;
