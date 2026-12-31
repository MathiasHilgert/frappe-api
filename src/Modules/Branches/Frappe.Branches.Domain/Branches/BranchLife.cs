namespace Frappe.Branches.Domain.Branches;

/// <summary>What happened to a branch, and when. What it is now follows from it, and is not kept apart.</summary>
/// <param name="LaunchedAt">When it was put in service. None while it is in preparation.</param>
/// <param name="LastDay">The last day of work it serves, when somebody chose one.</param>
/// <param name="ClosedForGoodAt">When it was closed for good.</param>
internal sealed record BranchLife(DateTimeOffset? LaunchedAt, DateOnly? LastDay, DateTimeOffset? ClosedForGoodAt)
{
    public BranchState State =>
        this switch
        {
            { ClosedForGoodAt: not null } => BranchState.ClosedForGood,
            { LaunchedAt: not null } => BranchState.InService,
            _ => BranchState.InPreparation,
        };

    /// <summary>
    /// What it is on a day of work. Once its last day ended it is closed for good, whether somebody wrote it down
    /// already or not.
    /// </summary>
    public BranchState StateOn(DateOnly day) =>
        State is BranchState.InService && day > LastDay ? BranchState.ClosedForGood : State;

    /// <summary>Whether it serves on a day of work. The last one counts whole, with its small hours.</summary>
    public bool ServesOn(DateOnly day) => StateOn(day) is BranchState.InService;
}
