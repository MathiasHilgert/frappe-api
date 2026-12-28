namespace Frappe.Businesses.Application.Owners.ListOwners;

/// <summary>The owners of a business.</summary>
/// <param name="Items">All of them, the primary one first and then by when they came in. There are ten at most.</param>
internal sealed record BusinessOwners(IReadOnlyList<BusinessOwner> Items);
