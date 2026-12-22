using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Domain.Registrations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.ConfirmRegistration;

[System]
internal sealed record CreateAccount(RegistrationId RegistrationId) : ICommand<Result<SessionHolder>>;
