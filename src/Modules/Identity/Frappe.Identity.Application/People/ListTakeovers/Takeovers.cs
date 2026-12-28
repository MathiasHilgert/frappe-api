using Frappe.Identity.Contracts;

namespace Frappe.Identity.Application.People.ListTakeovers;

/// <summary>Each time somebody else had the account of one person, which is hardly ever more than one.</summary>
internal sealed record Takeovers(IReadOnlyList<AccountTakeover> Times);
