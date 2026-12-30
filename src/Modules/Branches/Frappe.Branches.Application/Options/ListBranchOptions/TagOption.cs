namespace Frappe.Branches.Application.Options.ListBranchOptions;

/// <summary>Something a branch says it has. One that is not marked was not said: it is not told as missing.</summary>
/// <param name="Code">What the branch keeps. It never changes.</param>
/// <param name="Group">What it is about: <c>space</c>, <c>comforts</c>, <c>accessibility</c> or <c>mood</c>.</param>
/// <param name="GroupName">What that group is called.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsRetired">Whether it is there only to name what somebody chose before: nobody chooses it now.</param>
internal sealed record TagOption(string Code, string Group, string GroupName, string Name, bool IsRetired);
