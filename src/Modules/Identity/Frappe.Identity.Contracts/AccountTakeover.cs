namespace Frappe.Identity.Contracts;

/// <summary>That somebody else had an account for a while.</summary>
/// <param name="TakenAt">When its address was changed.</param>
/// <param name="GivenBackAt">When support gave it back.</param>
public sealed record AccountTakeover(DateTimeOffset TakenAt, DateTimeOffset GivenBackAt);
