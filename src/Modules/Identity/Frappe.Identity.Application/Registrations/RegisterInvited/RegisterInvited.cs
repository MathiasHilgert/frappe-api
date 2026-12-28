using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.RegisterInvited;

/// <summary>
/// Somebody who was invited asks for an account from the link in their mail. Having it proves the address, so they get
/// the account and a session at once.
/// </summary>
[Public, Slo(Availability = 99.9, LatencyP95Ms = 2500)]
internal sealed record RegisterInvited(
    AddressToken Token,
    PersonName GivenName,
    PersonName? FamilyName,
    NewPassword Password,
    DocumentVersion Terms,
    DocumentVersion Privacy,
    DeviceName? Device
) : ICommand<Result<SessionResponse>>;
