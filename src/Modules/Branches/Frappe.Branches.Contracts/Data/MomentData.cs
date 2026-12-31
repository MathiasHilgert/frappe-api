namespace Frappe.Branches.Contracts.Data;

/// <summary>A part of the day with a name, inside the hours of the branch. It opens nothing.</summary>
/// <param name="Moment">Its code, as <c>lunch</c>.</param>
/// <param name="Days">The days of the week it is on, as <c>monday</c>.</param>
/// <param name="Hours">
/// When it is. What starts before the hour its day of work ends is of its night: 01:00 of a Friday is the one from
/// Friday to Saturday. On a day with other hours it is cut to them.
/// </param>
public sealed record MomentData(string Moment, IReadOnlyList<string> Days, ShiftData Hours);
