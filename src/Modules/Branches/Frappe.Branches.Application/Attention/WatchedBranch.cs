using Frappe.Branches.Application.Branches;

namespace Frappe.Branches.Application.Attention;

/// <summary>A branch that may need something.</summary>
/// <param name="Stored">The branch.</param>
/// <param name="CreatedAt">When it was begun.</param>
internal sealed record WatchedBranch(StoredBranch Stored, DateTimeOffset CreatedAt);
