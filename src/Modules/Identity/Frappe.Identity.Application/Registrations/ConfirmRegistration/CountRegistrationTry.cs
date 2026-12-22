using Frappe.Identity.Application.Codes;
using Frappe.Identity.Domain.Registrations;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.ConfirmRegistration;

/// <summary>Counts a try, and says which code of the registration is being tried.</summary>
[System]
internal sealed record CountRegistrationTry(RegistrationId RegistrationId) : ICommand<Result<CountedTry>>;
