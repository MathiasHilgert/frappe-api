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
    ICodeFailures failures,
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
        var now = time.GetUtcNow();
        if (registration is not { Email: { } email, GivenName: { } name } || registration.Code.IsExpired(now))
            return Result.Of<Notification?>(null);

        if (await subjects.FindByEmailAsync(email, cancellationToken) is { Account: { } account })
            return AccountExistsMail.Write(email, account.Locale, console.SignIn);

        // It was used, and its owner has another address since: it makes no other account.
        if (await subjects.GetAsync(new(registration.Id.Value), cancellationToken) is not null)
            return Result.Of<Notification?>(null);

        // Somebody spent its tries while the mail waited.
        if (!registration.Code.IsGood(now))
            return Result.Of<Notification?>(null);

        // The address may have run out of tries while the mail waited: whoever typed the code would be told to wait.
        if (await failures.WaitAsync(email, cancellationToken) is not null)
            return Result.Of<Notification?>(null);

        var code = codes.Of(registration.Id, registration.Code.Number);
        return ActivationMail.Write(email, name, code, registration.Locale, console.Activate(code));
    }
}
