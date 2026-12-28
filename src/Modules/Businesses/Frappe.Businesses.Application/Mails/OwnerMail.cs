using Frappe.Identity.Contracts;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Mails;

/// <summary>Whom a mail about the owners goes to, and what it says.</summary>
/// <param name="To">Who reads it.</param>
/// <param name="Locale">The language of their account.</param>
/// <param name="Business">What the business is called.</param>
/// <param name="About">The other person of the mail.</param>
internal sealed record OwnerMail(IdentityPerson To, Locale Locale, string Business, IdentityPerson About);
