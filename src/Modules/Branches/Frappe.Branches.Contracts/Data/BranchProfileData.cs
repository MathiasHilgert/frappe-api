namespace Frappe.Branches.Contracts.Data;

/// <summary>What a branch tells of itself, whole, as other modules hear it. It does not say its contact.</summary>
/// <param name="Language">The language it writes in.</param>
/// <param name="Tags">What it says it has, by its codes.</param>
public sealed record BranchProfileData(string Language, IReadOnlyList<string> Tags);
