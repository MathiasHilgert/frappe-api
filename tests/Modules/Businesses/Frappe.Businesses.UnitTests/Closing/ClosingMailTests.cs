using Frappe.Businesses.Application.Closing.MailBusinessClosed;
using Frappe.Businesses.Application.Closing.MailBusinessReopened;
using Frappe.Businesses.Application.Closing.MailClosingSoon;
using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Identity.Contracts;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Closing;

/// <summary>The three mails of a closure, whole, in each language of the system.</summary>
public sealed class ClosingMailTests
{
    private const string Support = "support@example.com";

    private static readonly IdentityPerson Juana = Person("Juana", "Pérez");
    private static readonly IdentityPerson Martin = Person("Martín", "Gómez");
    private static readonly Uri Page = new("https://console.test/businesses/1");

    [Test]
    [Arguments(
        "en",
        "La Esquina was closed",
        "Juana Pérez closed it. From now on it can only be looked at. Juana Pérez can open it again before February 3, 2027.",
        "You closed it. From now on it can only be looked at. You can open it again before February 3, 2027."
    )]
    [Arguments(
        "es",
        "La Esquina se cerró",
        "Juana Pérez lo cerró. Desde ahora solo se puede mirar. Juana Pérez puede volver a abrirlo antes del 3 de febrero de 2027.",
        "Lo cerraste. Desde ahora solo se puede mirar. Puedes volver a abrirlo antes del 3 de febrero de 2027."
    )]
    [Arguments(
        "es-AR",
        "La Esquina se cerró",
        "Juana Pérez lo cerró. Desde ahora solo se puede mirar. Juana Pérez puede volver a abrirlo antes del 3 de febrero de 2027.",
        "Lo cerraste. Desde ahora solo se puede mirar. Podés volver a abrirlo antes del 3 de febrero de 2027."
    )]
    public async Task Closed(string language, string subject, string body, string ofPrimary)
    {
        var mail = BusinessClosedMail.Write(To(Martin, language), Page, Support);
        var own = BusinessClosedMail.Write(To(Juana, language), Page, Support);

        await Assert.That((mail.Subject, own.Subject)).IsEqualTo((subject, subject));
        await Assert.That(mail.Text).Contains(body).And.Contains(Page.AbsoluteUri).And.Contains(Support);
        await Assert.That(own.Text).Contains(ofPrimary);
    }

    [Test]
    [Arguments(
        "en",
        "La Esquina closes for good on February 3, 2027",
        "Juana Pérez can still open it again before that day.",
        "You can still open it again before that day.",
        "If you would rather have its data erased, write to us at"
    )]
    [Arguments(
        "es",
        "La Esquina se cierra del todo el 3 de febrero de 2027",
        "Juana Pérez todavía puede volver a abrirlo antes de ese día. Después nadie podrá entrar",
        "Todavía puedes volver a abrirlo antes de ese día. Después nadie podrá entrar",
        "Si prefieres que borremos sus datos, escríbenos a"
    )]
    [Arguments(
        "es-AR",
        "La Esquina se cierra del todo el 3 de febrero de 2027",
        "Juana Pérez todavía puede volver a abrirlo antes de ese día. Después nadie va a poder entrar",
        "Todavía podés volver a abrirlo antes de ese día. Después nadie va a poder entrar",
        "Si preferís que borremos sus datos, escribinos a"
    )]
    public async Task Soon(string language, string subject, string body, string ofPrimary, string footer)
    {
        var mail = ClosingSoonMail.Write(To(Martin, language), Page, Support);
        var own = ClosingSoonMail.Write(To(Juana, language), Page, Support);

        await Assert.That((mail.Subject, own.Subject)).IsEqualTo((subject, subject));
        await Assert.That(mail.Text).Contains(body).And.Contains(Page.AbsoluteUri).And.Contains(footer);
        await Assert.That(own.Text).Contains(ofPrimary).And.Contains(Support);
    }

    [Test]
    [Arguments("en", "It is suspended too, and has to stop being so before it can be opened again.")]
    [Arguments("es", "También está suspendido, y eso tiene que levantarse antes de volver a abrirlo. Escríbenos a")]
    [Arguments("es-AR", "También está suspendido, y eso se tiene que levantar antes de volver a abrirlo. Escribinos a")]
    public async Task OneThatIsSuspended_SaysWhoToWriteTo(string language, string footer)
    {
        var closed = BusinessClosedMail.Write(To(Juana, language, isSuspended: true), Page, Support);
        var soon = ClosingSoonMail.Write(To(Juana, language, isSuspended: true), Page, Support);

        await Assert.That(closed.Text).Contains(footer).And.Contains(Support);
        await Assert.That(soon.Text).Contains(footer).And.Contains(Support);
    }

    [Test]
    [Arguments("en", "La Esquina is open again", "Juana Pérez opened it again.", "You opened it again.")]
    [Arguments("es", "La Esquina volvió a abrir", "Juana Pérez lo volvió a abrir.", "Lo volviste a abrir.")]
    [Arguments("es-AR", "La Esquina volvió a abrir", "Juana Pérez lo volvió a abrir.", "Lo volviste a abrir.")]
    public async Task Reopened(string language, string subject, string body, string ofPrimary)
    {
        var mail = BusinessReopenedMail.Write(To(Martin, language), isBySupport: false, Page);
        var own = BusinessReopenedMail.Write(To(Juana, language), isBySupport: false, Page);

        await Assert.That((mail.Subject, own.Subject)).IsEqualTo((subject, subject));
        await Assert.That(mail.Text).Contains(body).And.Contains(Page.AbsoluteUri);
        await Assert.That(own.Text).Contains(ofPrimary);
    }

    private static IdentityPerson Person(string givenName, string familyName) =>
        new(Guid.CreateVersion7(), givenName, familyName, "somebody@example.com", "es");

    /// <summary>It is midday of the third in Greenwich, and the third is over nowhere.</summary>
    private static OwnerMail To(IdentityPerson person, string language, bool isSuspended = false)
    {
        DateTimeOffset closesOn = new(2027, 2, 3, 12, 0, 0, TimeSpan.Zero);
        BusinessLife life = new(
            closesOn.AddDays(-30),
            closesOn,
            isSuspended ? closesOn.AddDays(-40) : null,
            ArchivedAt: null,
            ErasedAt: null
        );
        var locale = Locale.Create(language).Value;
        return new(person, locale, BusinessBuilder.Mailed(life, new(Juana.Id)), Juana);
    }
}
