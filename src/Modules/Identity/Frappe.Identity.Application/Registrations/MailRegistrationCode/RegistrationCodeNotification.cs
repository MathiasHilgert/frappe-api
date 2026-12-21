using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Identity.Application.Registrations.MailRegistrationCode;

/// <summary>
/// Asks for the mail of a registration. It carries no code and no address: whoever writes the mail works them out.
/// </summary>
[InternalMessage("notification.registration_code", IsGlobal = true)]
internal sealed record RegistrationCodeNotification(Guid RegistrationId) : INotification;
