namespace Frappe.Branches.Application.Schedules.GetOpening;

/// <summary>Whether a branch is open at a moment, with what is loaded today.</summary>
/// <param name="AsOf">The moment, with the offset of the branch.</param>
/// <param name="Opening">What it is then.</param>
internal sealed record OpeningResponse(DateTimeOffset AsOf, ShownOpening Opening);
