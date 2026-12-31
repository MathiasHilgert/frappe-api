namespace Frappe.Branches.Application.Branches;

/// <summary>How many branches a business may have, and how many it has. One closed for good does not count.</summary>
internal sealed record BranchRoom(int Limit, int Counted);
