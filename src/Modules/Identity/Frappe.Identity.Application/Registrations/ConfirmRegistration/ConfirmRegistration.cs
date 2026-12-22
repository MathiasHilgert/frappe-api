using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.ConfirmRegistration;

/// <summary>Somebody gives the code of the mail: the address is theirs, and the account exists.</summary>
[Public, Slo(Availability = 99.9, LatencyP95Ms = 500)]
internal sealed record ConfirmRegistration(RegistrationId RegistrationId, OneTimeCode Code, DeviceName? Device)
    : ICommand<Result<SessionResponse>>;
