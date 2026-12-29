namespace Frappe.Branches.Application.Branches;

/// <summary>A city or a town.</summary>
/// <param name="Code">What the branch keeps of it.</param>
/// <param name="Name">Its official name.</param>
internal sealed record NamedLocality(string Code, string Name);
