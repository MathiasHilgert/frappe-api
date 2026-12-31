using System.Text.Json.Serialization;
using Frappe.Branches.Application.Schedules;

namespace Frappe.Branches.Presentation.Stops;

/// <summary>A stop of every week.</summary>
/// <param name="Weekday">Its day.</param>
/// <param name="From">The first day of work it counts: today or later.</param>
/// <param name="Until">The last one; none when it goes on.</param>
internal sealed record RepetitionRequest(
    [property: JsonRequired] Weekday Weekday,
    [property: JsonRequired] DateOnly From,
    DateOnly? Until = null
);
