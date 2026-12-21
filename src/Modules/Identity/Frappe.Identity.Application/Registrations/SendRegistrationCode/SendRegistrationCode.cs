using Frappe.Identity.Domain.Registrations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.SendRegistrationCode;

/// <summary>The mail did not arrive, or its code is no longer good.</summary>
[Public]
internal sealed record SendRegistrationCode(RegistrationId RegistrationId) : ICommand<Result<RegistrationResponse>>;
