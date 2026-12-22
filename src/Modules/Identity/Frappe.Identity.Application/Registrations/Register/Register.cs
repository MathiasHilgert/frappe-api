using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.Register;

/// <summary>Somebody asks for an account. There is none until they give the code sent to that address.</summary>
[Public, Slo(Availability = 99.9, LatencyP95Ms = 2500)]
internal sealed record Register(
    PersonName GivenName,
    PersonName? FamilyName,
    Email Email,
    NewPassword Password,
    DocumentVersion Terms,
    DocumentVersion Privacy
) : ICommand<Result<RegistrationResponse>>;
