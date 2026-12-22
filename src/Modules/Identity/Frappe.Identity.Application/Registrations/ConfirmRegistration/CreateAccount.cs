using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.ConfirmRegistration;

[System]
internal sealed record CreateAccount(RegistrationId RegistrationId) : ICommand<Result<SubjectId>>;
