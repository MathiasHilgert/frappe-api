namespace Frappe.Branches.Application.Schedules;

/// <summary>What happened in one branch of a group.</summary>
internal enum GroupOutcome
{
    /// <summary>It has what was asked.</summary>
    Loaded = 0,

    /// <summary>It had something on those days, and was left as it was.</summary>
    AlreadyHasOne = 1,

    /// <summary>There is no such branch in this business.</summary>
    NotFound = 2,

    /// <summary>It cannot be in this branch: the code says why.</summary>
    Refused = 3,
}
