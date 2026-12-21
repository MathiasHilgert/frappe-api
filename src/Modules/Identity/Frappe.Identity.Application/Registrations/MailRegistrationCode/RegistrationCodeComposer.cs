using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Registrations.MailRegistrationCode.AccountExists;
using Frappe.Identity.Application.Registrations.MailRegistrationCode.Activation;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Primitives;

namespace Frappe.Identity.Application.Registrations.MailRegistrationCode;

/// <summary>
/// Whoever registers with an address that has an account is told nothing: its owner is, in their own language, and
/// gets no code.
/// </summary>
internal sealed class RegistrationCodeComposer(
    IRegistrationRepository registrations,
    ISubjectRepository subjects,
    ICodes codes,
    IConsoleLinks console,
    TimeProvider time
) : INotificationComposer<RegistrationCodeNotification>
{
    public async ValueTask<Result<Notification?>> ComposeAsync(
        RegistrationCodeNotification notification,
        CancellationToken cancellationToken
    )
    {
        var registration = await registrations.GetAsync(new(notification.RegistrationId), cancellationToken);

        // A mail that waited longer than its code lasts would only confuse: they already asked for another.
        if (
            registration is not { Email: { } email, GivenName: { } name }
            || registration.Code.IsExpired(time.GetUtcNow())
        )
            return Result.Of<Notification?>(null);

        if (await subjects.FindByEmailAsync(email, cancellationToken) is { Account: { } account })
            return AccountExistsMail.Write(email, account.Locale, console.SignIn);

        var code = codes.Of(registration.Id, registration.Code.Number);
        return ActivationMail.Write(email, name, code, registration.Locale, console.Activate(registration.Id, code));
    }
}
