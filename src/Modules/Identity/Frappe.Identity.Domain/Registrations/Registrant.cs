using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Domain;

namespace Frappe.Identity.Domain.Registrations;

/// <summary>What a person says of themselves when they register, and the versions they accept.</summary>
internal sealed record Registrant(
    PersonName GivenName,
    PersonName? FamilyName,
    Email Email,
    Locale Locale,
    DocumentVersion Terms,
    DocumentVersion Privacy
);
