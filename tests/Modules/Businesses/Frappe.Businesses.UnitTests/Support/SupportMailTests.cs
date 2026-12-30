using Frappe.Businesses.Application.Closing.MailBusinessReopened;
using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Support.MailBusinessReinstated;
using Frappe.Businesses.Application.Support.MailBusinessSuspended;
using Frappe.Businesses.Application.Support.MailTakeoverUndone;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Identity.Contracts;
using Frappe.Platform.Domain;

namespace Frappe.Businesses.UnitTests.Support;

/// <summary>The mails of what support does, whole, in each language of the system.</summary>
public sealed class SupportMailTests
{
    private const string Support = "support@example.com";

    private static readonly IdentityPerson Juana = Person("Juana", "Pérez");
    private static readonly IdentityPerson Martin = Person("Martín", "Gómez");
    private static readonly Uri Page = new("https://console.test/businesses/1");

    [Test]
    [Arguments("en", "La Esquina is suspended", "Write to us and we will sort it out.", "Write to support")]
    [Arguments("es", "Suspendimos La Esquina", "Escríbenos y lo resolvemos.", "Escribir a soporte")]
    [Arguments("es-AR", "Suspendimos La Esquina", "Escribinos y lo resolvemos.", "Escribir a soporte")]
    public async Task Suspended(string language, string subject, string body, string button)
    {
        var mail = BusinessSuspendedMail.Write(To(Martin, language), SuspensionReason.Review, new($"mailto:{Support}"));

        await Assert.That(mail.Subject).IsEqualTo(subject);
        await Assert.That(mail.Text).Contains(body).And.Contains($"{button}: {Support}");
        await Assert.That(mail.Html!.ToString()).Contains($"href=\"mailto:{Support}\"");
    }

    [Test]
    [Arguments(SuspensionReason.Identity, "whether its name or its logo belong", "si su nombre o su logo son")]
    [Arguments(SuspensionReason.Misuse, "that our terms do not allow", "que nuestros términos no permiten")]
    [Arguments(SuspensionReason.Security, "unusual activity", "actividad fuera de lo común")]
    [Arguments(SuspensionReason.Review, "We are reviewing it.", "Lo estamos revisando.")]
    public async Task EachReason_HasItsWords(object reason, string english, string spanish)
    {
        Uri support = new($"mailto:{Support}");

        var one = BusinessSuspendedMail.Write(To(Martin, "en"), (SuspensionReason)reason, support);
        var other = BusinessSuspendedMail.Write(To(Martin, "es"), (SuspensionReason)reason, support);

        await Assert.That(one.Text).Contains(english);
        await Assert.That(other.Text).Contains(spanish);
    }

    [Test]
    [Arguments(
        "en",
        "La Esquina is no longer suspended",
        "everything works as before",
        "but it is still closed. Whoever is in charge can open it again before February 3, 2027."
    )]
    [Arguments(
        "es",
        "Levantamos la suspensión de La Esquina",
        "Todo funciona como antes",
        "Pero sigue cerrado: quien está a cargo puede volver a abrirlo antes del 3 de febrero de 2027."
    )]
    public async Task Reinstated(string language, string subject, string body, string ofClosed)
    {
        var mail = BusinessReinstatedMail.Write(To(Martin, language), Page);
        var closed = BusinessReinstatedMail.Write(To(Martin, language, isClosing: true), Page);

        await Assert.That((mail.Subject, closed.Subject)).IsEqualTo((subject, subject));
        await Assert.That(mail.Text).Contains(body).And.Contains(Page.AbsoluteUri);
        await Assert.That(closed.Text).Contains(ofClosed);
    }

    [Test]
    [Arguments("en", "La Esquina is open again", "Support brought it back.")]
    [Arguments("es", "La Esquina volvió a abrir", "Soporte lo recuperó.")]
    public async Task Recovered(string language, string subject, string body)
    {
        var mail = BusinessReopenedMail.Write(To(Juana, language), isBySupport: true, Page);

        await Assert.That(mail.Subject).IsEqualTo(subject);
        await Assert.That(mail.Text).Contains(body);
    }

    [Test]
    [Arguments(
        "en",
        "You are in charge of La Esquina",
        "Somebody else used your account. Anyone they let in is out",
        "If they changed its data, removed another owner or closed it, that was not undone.",
        "You are no longer part of La Esquina",
        "Support undid some changes that Juana Pérez did not make",
        "Juana Pérez is in charge of La Esquina again",
        "You are still among the owners."
    )]
    [Arguments(
        "es",
        "La Esquina está a tu cargo",
        "Alguien más usó tu cuenta. Quien haya entrado por eso ya no es dueño",
        "Si cambió los datos, quitó a otro dueño o cerró el negocio, eso no se deshizo.",
        "Ya no formas parte de La Esquina",
        "Soporte deshizo unos cambios que Juana Pérez no había hecho",
        "La Esquina vuelve a estar a cargo de Juana Pérez",
        "Sigues entre los dueños."
    )]
    [Arguments(
        "es-AR",
        "La Esquina está a tu cargo",
        "Alguien más usó tu cuenta. Quien haya entrado por eso ya no es dueño",
        "Si cambió los datos, quitó a otro dueño o cerró el negocio, eso no se deshizo.",
        "Ya no formás parte de La Esquina",
        "Soporte deshizo unos cambios que Juana Pérez no había hecho",
        "La Esquina vuelve a estar a cargo de Juana Pérez",
        "Seguís entre los dueños."
    )]
    public async Task TakeoverUndone(
        string language,
        string title,
        string body,
        string rest,
        string titleOfOut,
        string bodyOfOut,
        string titleOfOther,
        string bodyOfOther
    )
    {
        var owner = TakeoverUndoneMail.Write(To(Juana, language), TakeoverReader.Owner, Page, Support)!;
        var gone = TakeoverUndoneMail.Write(To(Martin, language), TakeoverReader.Out, Page, Support)!;
        var stays = TakeoverUndoneMail.Write(To(Martin, language), TakeoverReader.Previous, Page, Support)!;

        await Assert.That((owner.Subject, gone.Subject, stays.Subject)).IsEqualTo((title, titleOfOut, titleOfOther));
        await Assert.That(owner.Text).Contains(body).And.Contains(Page.AbsoluteUri).And.Contains(Support);
        // Only what they let in is undone: the mail does not let its owner believe that the rest was too.
        await Assert.That(owner.Text).Contains(rest);
        // Whoever is out may be the one who took the account: they are not told that anybody noticed.
        await Assert.That(gone.Text).Contains(bodyOfOut).And.Contains(Support).And.DoesNotContain(Page.AbsoluteUri);
        await Assert.That(stays.Text).Contains(bodyOfOther).And.Contains(Page.AbsoluteUri);
    }

    /// <summary>She passed it on since, so it is of somebody else by right.</summary>
    [Test]
    [Arguments(
        "en",
        "We went over the owners of La Esquina",
        "Somebody else used your account",
        "The business stays with whoever has it now.",
        "The business is still yours."
    )]
    [Arguments(
        "es",
        "Revisamos quiénes son los dueños de La Esquina",
        "quitamos a dueños que habían entrado por eso",
        "El negocio sigue a cargo de quien lo tiene ahora.",
        "El negocio sigue a tu cargo."
    )]
    [Arguments(
        "es-AR",
        "Revisamos quiénes son los dueños de La Esquina",
        "quitamos a dueños que habían entrado por eso",
        "El negocio sigue a cargo de quien lo tiene ahora.",
        "El negocio sigue a tu cargo."
    )]
    public async Task TakeoverUndone_OfABusinessThatIsOfAnother(
        string language,
        string title,
        string body,
        string kept,
        string bodyOfPrimary
    )
    {
        var owner = TakeoverUndoneMail.Write(OfMartin(Juana, language), TakeoverReader.Owner, Page, Support)!;
        var primary = TakeoverUndoneMail.Write(OfMartin(Martin, language), TakeoverReader.Primary, Page, Support)!;
        // It changed hands before these left, so what they say is not true any more.
        var previous = TakeoverUndoneMail.Write(OfMartin(Martin, language), TakeoverReader.Previous, Page, Support);
        var late = TakeoverUndoneMail.Write(To(Martin, language), TakeoverReader.Primary, Page, Support);

        await Assert.That((owner.Subject, primary.Subject)).IsEqualTo((title, title));
        await Assert.That(owner.Text).Contains(body).And.Contains(kept).And.Contains(Page.AbsoluteUri);
        // Only whose account it was is told that somebody had it.
        await Assert
            .That(primary.Text)
            .Contains(bodyOfPrimary)
            .And.Contains("Juana Pérez")
            .And.Contains(Page.AbsoluteUri);
        await Assert.That((previous, late)).IsEqualTo((null, null));
    }

    /// <summary>It may be going to whoever had the account, so nobody is taken for its owner by default.</summary>
    [Test]
    public async Task TakeoverUndone_ThatDoesNotSayWhoReadsIt_IsNotSent()
    {
        var mail = TakeoverUndoneMail.Write(To(Juana, "en"), default, Page, Support);

        await Assert.That(mail).IsNull();
    }

    private static OwnerMail OfMartin(IdentityPerson person, string language)
    {
        var mail = To(person, language);
        return mail with { Business = BusinessBuilder.Mailed(mail.Business.Life, new(Martin.Id)) };
    }

    private static IdentityPerson Person(string givenName, string familyName) =>
        new(Guid.CreateVersion7(), givenName, familyName, "somebody@example.com", "es");

    private static OwnerMail To(IdentityPerson person, string language, bool isClosing = false)
    {
        DateTimeOffset closesOn = new(2027, 2, 3, 12, 0, 0, TimeSpan.Zero);
        BusinessLife life = new(
            isClosing ? closesOn.AddDays(-30) : null,
            isClosing ? closesOn : null,
            SuspendedAt: null,
            ArchivedAt: null,
            ErasedAt: null
        );
        var locale = Locale.Create(language).Value;
        return new(person, locale, BusinessBuilder.Mailed(life, new(Juana.Id)), Juana);
    }
}
