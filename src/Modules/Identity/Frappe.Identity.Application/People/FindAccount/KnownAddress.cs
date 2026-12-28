using Frappe.Platform.Domain;

namespace Frappe.Identity.Application.People.FindAccount;

/// <summary>What there is to say of an address.</summary>
/// <param name="Language">The language of its account; none when it has no account.</param>
internal sealed record KnownAddress(Locale? Language);
