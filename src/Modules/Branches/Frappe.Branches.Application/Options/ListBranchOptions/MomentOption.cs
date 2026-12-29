namespace Frappe.Branches.Application.Options.ListBranchOptions;

/// <summary>A part of the day with a name.</summary>
/// <param name="Code">What the hours keep. It never changes.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsRetired">Whether it is there only to name what somebody chose before: nobody chooses it now.</param>
internal sealed record MomentOption(string Code, string Name, bool IsRetired);
