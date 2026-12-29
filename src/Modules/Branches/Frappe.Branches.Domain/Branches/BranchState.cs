namespace Frappe.Branches.Domain.Branches;

/// <summary>Being closed for the night, on vacation or paused is no state: its hours say it.</summary>
internal enum BranchState
{
    InPreparation = 0,
    InService = 1,
    ClosedForGood = 2,
}
