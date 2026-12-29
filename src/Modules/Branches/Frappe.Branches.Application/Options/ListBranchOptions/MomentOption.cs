namespace Frappe.Branches.Application.Options.ListBranchOptions;

/// <summary>A part of the day with a name.</summary>
/// <param name="Code">What the hours keep. It never changes.</param>
/// <param name="Name">Its name.</param>
internal sealed record MomentOption(string Code, string Name);
