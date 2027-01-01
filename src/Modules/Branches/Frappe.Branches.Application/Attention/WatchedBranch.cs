using Frappe.Branches.Application.Branches;

namespace Frappe.Branches.Application.Attention;

/// <summary>A branch that may need something.</summary>
/// <param name="Whole">The branch.</param>
/// <param name="CreatedAt">When it was begun.</param>
internal sealed record WatchedBranch(WholeBranch Whole, DateTimeOffset CreatedAt);
