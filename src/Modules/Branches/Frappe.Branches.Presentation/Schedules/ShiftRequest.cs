using System.Text.Json.Serialization;

namespace Frappe.Branches.Presentation.Schedules;

/// <summary>From one hour to another, as <c>19:00</c> and <c>01:00</c>.</summary>
/// <param name="From">When it opens. It is of the day it opens.</param>
/// <param name="To">When it closes: on the next day when it is not after the other one.</param>
internal sealed record ShiftRequest([property: JsonRequired] string From, [property: JsonRequired] string To);
