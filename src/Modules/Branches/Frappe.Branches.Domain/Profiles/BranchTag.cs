using Frappe.Branches.Domain.Options;

namespace Frappe.Branches.Domain.Profiles;

/// <summary>Something that a branch says it has, in the place it was said.</summary>
/// <param name="Code">Which tag it is.</param>
/// <param name="Position">Its place among the ones of the branch; the first is zero.</param>
internal sealed record BranchTag(TagCode Code, int Position);
