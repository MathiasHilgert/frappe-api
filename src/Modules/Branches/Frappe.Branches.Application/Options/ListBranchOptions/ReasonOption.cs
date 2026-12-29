namespace Frappe.Branches.Application.Options.ListBranchOptions;

/// <summary>Why a branch closes.</summary>
/// <param name="Code">What is kept of it. It never changes.</param>
/// <param name="IsForGood">Whether it is a reason to close for good, or for a while.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsRetired">Whether it is there only to name what somebody chose before: nobody chooses it now.</param>
internal sealed record ReasonOption(string Code, bool IsForGood, string Name, bool IsRetired);
