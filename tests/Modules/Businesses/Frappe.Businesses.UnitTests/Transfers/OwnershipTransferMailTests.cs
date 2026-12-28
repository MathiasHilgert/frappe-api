using Frappe.Businesses.Application.Transfers.MailOwnershipTransferDeclined;
using Frappe.Businesses.Application.Transfers.MailOwnershipTransferOffered;
using Frappe.Businesses.Application.Transfers.MailOwnershipTransferOfferSent;
using Frappe.Businesses.Application.Transfers.MailOwnershipTransferred;
using Frappe.Identity.Contracts;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Transfers;

/// <summary>The four mails of a transfer, whole, in each language of the system.</summary>
public sealed class OwnershipTransferMailTests
{
    private static readonly IdentityPerson Juana = new(
        Guid.CreateVersion7(),
        "Juana",
        "Pérez",
        "juana@example.com",
        "es"
    );
    private static readonly IdentityPerson Martin = new(
        Guid.CreateVersion7(),
        "Martín",
        "Gómez",
        "martin@example.com",
        "es"
    );
    private static readonly Uri Page = new("https://console.test/businesses/1");

    [Test]
    [Arguments(
        "en",
        "Juana Pérez wants to put you in charge of La Esquina",
        "If you accept, only you will be able to close the business and add or remove owners. Juana stays among the owners.",
        "It expires on January 3."
    )]
    [Arguments(
        "es",
        "Juana Pérez quiere dejarte a cargo de La Esquina",
        "Si aceptas, solo tú podrás cerrar el negocio y sumar o quitar dueños. Juana sigue entre los dueños.",
        "Vence el 3 de enero."
    )]
    [Arguments(
        "es-AR",
        "Juana Pérez quiere dejarte a cargo de La Esquina",
        "Si aceptás, solo vos vas a poder cerrar el negocio y sumar o quitar dueños. Juana sigue entre los dueños.",
        "Vence el 3 de enero."
    )]
    public async Task Offer(string language, string subject, string body, string expires)
    {
        var mail = OwnershipTransferOfferedMail.Write(
            Martin.Email,
            Juana,
            BusinessBuilder.Mailed(),
            new(2027, 1, 4, 11, 59, 0, TimeSpan.Zero),
            Locale.Create(language).Value,
            Page
        );

        await Assert.That(mail.Subject).IsEqualTo(subject);
        await Assert.That(mail.Text).Contains(body).And.Contains(expires).And.Contains(Page.AbsoluteUri);
    }

    [Test]
    [Arguments(
        "en",
        "You offered to put Martín Gómez in charge of La Esquina",
        "Nothing changes until they accept. From then on, only Martín will be able to close the business and add or remove owners.",
        "Was it not you? Cancel the transfer and change your password as soon as you can."
    )]
    [Arguments(
        "es",
        "Ofreciste dejar La Esquina a cargo de Martín Gómez",
        "Nada cambia hasta que acepte. Desde ese momento, solo Martín podrá cerrar el negocio y sumar o quitar dueños.",
        "¿No fuiste tú? Cancela el traspaso y cambia tu contraseña cuanto antes."
    )]
    [Arguments(
        "es-AR",
        "Ofreciste dejar La Esquina a cargo de Martín Gómez",
        "Nada cambia hasta que acepte. Desde ese momento, solo Martín podrá cerrar el negocio y sumar o quitar dueños.",
        "¿No fuiste vos? Cancelá el traspaso y cambiá tu contraseña cuanto antes."
    )]
    public async Task OfferSent(string language, string subject, string body, string warning)
    {
        var mail = OwnershipTransferOfferSentMail.Write(
            Juana.Email,
            Martin,
            BusinessBuilder.Mailed(),
            Locale.Create(language).Value,
            Page
        );

        await Assert.That(mail.Subject).IsEqualTo(subject);
        await Assert.That(mail.Text).Contains(body).And.Contains(warning).And.Contains(Page.AbsoluteUri);
        await Assert.That(mail.Html!.ToString()).Contains(Page.AbsoluteUri);
    }

    [Test]
    [Arguments(
        "en",
        "Martín Gómez did not accept the transfer",
        "La Esquina is still in your charge. You can offer it to another owner."
    )]
    [Arguments(
        "es",
        "Martín Gómez no aceptó el traspaso",
        "La Esquina sigue a tu cargo. Puedes ofrecérselo a otro dueño."
    )]
    [Arguments(
        "es-AR",
        "Martín Gómez no aceptó el traspaso",
        "La Esquina sigue a tu cargo. Podés ofrecérselo a otro dueño."
    )]
    public async Task Refusal(string language, string subject, string body)
    {
        var mail = OwnershipTransferDeclinedMail.Write(
            Juana.Email,
            Martin,
            BusinessBuilder.Mailed(),
            Locale.Create(language).Value,
            Page
        );

        await Assert.That(mail.Subject).IsEqualTo(subject);
        await Assert.That(mail.Text).Contains(body).And.Contains(Page.AbsoluteUri);
    }

    [Test]
    [Arguments(
        "en",
        "Martín Gómez is now in charge of La Esquina",
        "If invitations were waiting for an answer, they were cancelled.",
        "Was it not you? Write to us as soon as you can at support@example.com."
    )]
    [Arguments(
        "es",
        "La Esquina ahora está a cargo de Martín Gómez",
        "Si había invitaciones esperando respuesta, se cancelaron.",
        "¿No fuiste tú? Escríbenos cuanto antes a support@example.com."
    )]
    [Arguments(
        "es-AR",
        "La Esquina ahora está a cargo de Martín Gómez",
        "Si había invitaciones esperando respuesta, se cancelaron.",
        "¿No fuiste vos? Escribinos cuanto antes a support@example.com."
    )]
    public async Task Transfer(string language, string subject, string invitations, string support)
    {
        var mail = OwnershipTransferredMail.Write(
            Juana.Email,
            Juana,
            Martin,
            BusinessBuilder.Mailed(),
            Locale.Create(language).Value,
            Page,
            "support@example.com"
        );

        await Assert.That(mail.Subject).IsEqualTo(subject);
        await Assert.That(mail.Text).Contains(invitations).And.Contains("Juana Pérez").And.Contains(support);
        await Assert.That(mail.Html!.ToString()).Contains(support);
    }
}
