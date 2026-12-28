using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.Application.Mails;

/// <summary>What a mail says of a business, and who is told what happens in it.</summary>
/// <param name="Name">What it is called.</param>
/// <param name="Language">The language it writes in.</param>
/// <param name="PrimaryOwnerId">Its primary owner; none once it was erased.</param>
internal sealed record MailedBusiness(string Name, Locale Language, PersonId? PrimaryOwnerId);
