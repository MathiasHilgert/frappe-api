using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.Application.Registrations.RegisterInvited;

/// <summary>The address of a link, and which link it is: an account is made with each one once.</summary>
internal sealed record ProvenEmail(AddressLinkId Link, Email Email);
