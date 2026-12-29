namespace Frappe.Branches.Application.Schedules;

/// <summary>What happened in one branch of a group.</summary>
/// <param name="BranchId">The branch.</param>
/// <param name="Outcome">Whether it was loaded, and if not, why.</param>
/// <param name="Code">The error, when it was refused.</param>
/// <param name="Detail">What is wrong, when it was refused.</param>
internal sealed record GroupResult(Guid BranchId, GroupOutcome Outcome, string? Code, string? Detail);
