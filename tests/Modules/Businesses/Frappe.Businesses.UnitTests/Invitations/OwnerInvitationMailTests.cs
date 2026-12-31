using Frappe.Businesses.Application.Invitations.MailOwnerInvitation;
using Frappe.Identity.Contracts;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Invitations;

public sealed class OwnerInvitationMailTests
{
    private static readonly IdentityPerson Juana = new(
        Guid.CreateVersion7(),
        "Juana",
        "Pérez",
        "juana@example.com",
        "es"
    );

    [Test]
    [Arguments("en", "Juana Pérez invited you to La Esquina", "It expires on January 3, 2027.", "Don't know Juana?")]
    [Arguments("es", "Juana Pérez te invitó a La Esquina", "Vence el 3 de enero de 2027.", "¿No conoces a Juana?")]
    [Arguments("es-AR", "Juana Pérez te invitó a La Esquina", "Vence el 3 de enero de 2027.", "¿No conocés a Juana?")]
    [Arguments("es-CO", "Juana Pérez te invitó a La Esquina", "Vence el 3 de enero de 2027.", "¿No conoces a Juana?")]
    public async Task Mail_IsWhole_InEachLanguage(string language, string subject, string expires, string stranger)
    {
        var mail = Write(language, new(2027, 1, 4, 11, 59, 0, TimeSpan.Zero));

        await Assert.That(mail.Subject).IsEqualTo(subject);
        await Assert.That(mail.Text).Contains(expires).And.Contains(stranger);
        await Assert.That(mail.Text).Contains("https://console.test/invitations#token=abc");
        await Assert
            .That(mail.Html!.ToString())
            .Contains($"""<html lang="{language}">""")
            .And.Contains(expires)
            .And.Contains("""href="https://console.test/invitations#token=abc" """.TrimEnd());
    }

    /// <summary>English words with a French date among them, which say that they are French, are of no language.</summary>
    [Test]
    public async Task MailInALanguageNobodyWrote_IsEnglishWhole()
    {
        var mail = Write("fr", new(2027, 1, 4, 11, 59, 0, TimeSpan.Zero));

        await Assert.That(mail.Text).Contains("It expires on January 3, 2027.");
        await Assert.That(mail.Html!.ToString()).Contains("""<html lang="en">""");
    }

    /// <summary>Nobody knows the time zone of whoever reads it: no reader is told a day that is already too late.</summary>
    [Test]
    [Arguments("2027-01-04T11:59:00Z", "January 3, 2027")]
    [Arguments("2027-01-04T12:00:00Z", "January 4, 2027")]
    public async Task Expiry_IsADayThatIsNotOverAnywhereBeforeIt(string expiresAt, string told)
    {
        var mail = Write("en", DateTimeOffset.Parse(expiresAt, System.Globalization.CultureInfo.InvariantCulture));

        await Assert.That(mail.Text).Contains($"It expires on {told}.");
    }

    private static Platform.Application.Abstractions.Notifications.Notification Write(
        string language,
        DateTimeOffset expiresAt
    ) =>
        OwnerInvitationMail.Write(
            "ana@example.com",
            Juana,
            BusinessBuilder.Mailed(),
            expiresAt,
            Locale.Create(language).Value,
            new("https://console.test/invitations#token=abc")
        );
}
