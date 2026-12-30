using Frappe.Branches.Application.Branches;
using Frappe.Branches.Application.Branches.MailBranchClosed;
using Frappe.Branches.Application.Branches.MailBranchEnded;
using Frappe.Branches.Application.Branches.MailBranchMoved;
using Frappe.Branches.Application.Mails;
using Frappe.Branches.Domain.Branches;
using Frappe.Branches.Domain.Schedules;
using Frappe.Identity.Contracts;
using Frappe.Platform.Domain;
using static Frappe.Branches.UnitTests.BranchBuilder;
using static Frappe.Branches.UnitTests.TimetableBuilder;

namespace Frappe.Branches.UnitTests.Branches;

/// <summary>The two mails about a branch, whole, in each language of the system.</summary>
public sealed class BranchMailTests
{
    private const string Support = "support@example.com";

    private static readonly IdentityPerson Juana = Person("Juana", "Pérez");
    private static readonly IdentityPerson Martin = Person("Martín", "Gómez");
    private static readonly Uri Page = new("https://console.test/businesses/1/branches/2");

    [Test]
    [Arguments(
        "en",
        "Palermo was closed for good",
        "Martín Gómez closed this branch of La Esquina. It is no longer shown as open, and you keep all of its history.",
        "View the branch",
        "Did you not know? Talk to Martín Gómez, or open it again whenever you want.",
        "You closed this branch of La Esquina.",
        "You can open it again whenever you want."
    )]
    [Arguments(
        "es",
        "Palermo se cerró para siempre",
        "Martín Gómez cerró esta sucursal de La Esquina. Ya no figura abierta, y conservas toda su historia.",
        "Ver la sucursal",
        "¿No sabías nada? Háblalo con Martín Gómez, o reábrela cuando quieras.",
        "Cerraste esta sucursal de La Esquina.",
        "Puedes reabrirla cuando quieras."
    )]
    [Arguments(
        "es-AR",
        "Palermo se cerró para siempre",
        "Martín Gómez cerró esta sucursal de La Esquina. Ya no figura abierta, y conservás toda su historia.",
        "Ver la sucursal",
        "¿No sabías nada? Hablalo con Martín Gómez, o reabrila cuando quieras.",
        "Cerraste esta sucursal de La Esquina.",
        "Podés reabrirla cuando quieras."
    )]
    public async Task Closed(
        string language,
        string subject,
        string body,
        string button,
        string footer,
        string own,
        string ownFooter
    )
    {
        var branch = InService();
        Must(branch.Close(new("sold"), Today, Now));

        var mail = BranchClosedMail.Write(To(Juana, language, branch), lastDay: null, Page);
        var theirs = BranchClosedMail.Write(To(Martin, language, branch), lastDay: null, Page);

        await Assert.That((mail.Subject, theirs.Subject)).IsEqualTo((subject, subject));
        await Assert.That(mail.Text).IsEqualTo($"{subject}\n\n{body}\n\n{button}: {Page.AbsoluteUri}\n\n{footer}");
        await Assert.That(theirs.Text).Contains(own).And.Contains(ownFooter).And.DoesNotContain("Martín");
    }

    [Test]
    [Arguments(
        "en",
        "Palermo closes on March 31, 2027",
        "Martín Gómez chose that day as the last one. Until then it works as always.",
        "You chose that day as the last one."
    )]
    [Arguments(
        "es",
        "Palermo cierra el 31 de marzo de 2027",
        "Martín Gómez eligió ese día como el último. Hasta entonces funciona como siempre.",
        "Elegiste ese día como el último."
    )]
    [Arguments(
        "es-AR",
        "Palermo cierra el 31 de marzo de 2027",
        "Martín Gómez eligió ese día como el último. Hasta entonces funciona como siempre.",
        "Elegiste ese día como el último."
    )]
    public async Task LastDay(string language, string subject, string body, string own)
    {
        var branch = InService();
        Must(branch.SetLastDay(new(2027, 3, 31), new("sold"), Today, Now));

        var mail = BranchClosedMail.Write(To(Juana, language, branch), branch.LastDay, Page);
        var theirs = BranchClosedMail.Write(To(Martin, language, branch), branch.LastDay, Page);

        await Assert.That(mail.Subject).IsEqualTo(subject);
        await Assert.That(mail.Text).Contains(body);
        await Assert.That(theirs.Text).Contains(own).And.DoesNotContain("Martín");
    }

    /// <summary>It names nobody: whoever chose that day may be reading it.</summary>
    [Test]
    [Arguments(
        "en",
        "Palermo is closed for good",
        "The last day of this branch of La Esquina was March 31, 2027. It is no longer shown as open, and you keep all of its history.",
        "View the branch",
        "You can open it again whenever you want."
    )]
    [Arguments(
        "es",
        "Palermo ya cerró para siempre",
        "El último día de esta sucursal de La Esquina fue el 31 de marzo de 2027. Ya no figura abierta, y conservas toda su historia.",
        "Ver la sucursal",
        "Puedes reabrirla cuando quieras."
    )]
    [Arguments(
        "es-AR",
        "Palermo ya cerró para siempre",
        "El último día de esta sucursal de La Esquina fue el 31 de marzo de 2027. Ya no figura abierta, y conservás toda su historia.",
        "Ver la sucursal",
        "Podés reabrirla cuando quieras."
    )]
    public async Task Ended(string language, string subject, string body, string button, string footer)
    {
        var mail = BranchEndedMail.Write(To(Juana, language, InService()), new(2027, 3, 31), Page);

        await Assert.That(mail.Subject).IsEqualTo(subject);
        await Assert.That(mail.Text).IsEqualTo($"{subject}\n\n{body}\n\n{button}: {Page.AbsoluteUri}\n\n{footer}");
    }

    /// <summary>The hour is the one of the clocks of the branch: eighteen forty in Buenos Aires.</summary>
    [Test]
    [Arguments(
        "en",
        "Palermo has another address",
        "Martín Gómez changed it on January 4, 2027 at 6:40",
        "View the address",
        "Was it nobody of your team? Change your password and write to us at support@example.com."
    )]
    [Arguments(
        "es",
        "Palermo cambió de dirección",
        "Martín Gómez la cambió el 4 de enero de 2027 a las 18:40. Revisa que esté bien: ahí van a ir tus clientes.",
        "Ver la dirección",
        "¿No fue nadie de tu equipo? Cambia tu contraseña y escríbenos a support@example.com."
    )]
    [Arguments(
        "es-AR",
        "Palermo cambió de dirección",
        "Martín Gómez la cambió el 4 de enero de 2027 a las 18:40. Revisá que esté bien: ahí van a ir tus clientes.",
        "Ver la dirección",
        "¿No fue nadie de tu equipo? Cambiá tu contraseña y escribinos a support@example.com."
    )]
    public async Task Moved(string language, string subject, string body, string button, string footer)
    {
        DateTimeOffset movedAt = new(2027, 1, 4, 21, 40, 0, TimeSpan.Zero);

        var mail = BranchMovedMail.Write(To(Juana, language, InService()), movedAt, Page, Support);
        var theirs = BranchMovedMail.Write(To(Martin, language, InService()), movedAt, Page, Support);

        await Assert.That(mail.Subject).IsEqualTo(subject);
        await Assert.That(mail.Text.Replace('\u202F', ' ')).Contains(body).And.Contains(button).And.Contains(footer);
        await Assert.That(theirs.Text).DoesNotContain("Martín").And.Contains(footer);
    }

    /// <summary>Under our own address, what somebody typed is never a link.</summary>
    [Test]
    public async Task NameThatLooksLikeALink_IsText()
    {
        var branch = InService();
        Must(branch.Edit(new BranchChanges { Name = Name("gana.com") }, Today, Now));

        var mail = BranchMovedMail.Write(To(Juana, "es", branch), Now, Page, Support);

        await Assert.That(mail.Subject).DoesNotContain("gana.com").And.Contains("gana.\u200Bcom");
    }

    private static IdentityPerson Person(string givenName, string familyName) =>
        new(Guid.CreateVersion7(), givenName, familyName, "somebody@example.com", "es");

    private static MailedBranch To(IdentityPerson reader, string language, Branch branch) =>
        new(
            reader,
            Martin,
            Locale.Create(language).Value,
            new StoredBranch(branch, Schedule.Of(branch.Id, BuenosAires, Now), HasStops: false),
            "La Esquina",
            Logo: null
        );
}
