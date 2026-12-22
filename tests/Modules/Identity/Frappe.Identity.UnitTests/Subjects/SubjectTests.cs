using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Domain.Subjects.Events;
using Frappe.Platform.Domain;

namespace Frappe.Identity.UnitTests.Subjects;

public sealed class SubjectTests
{
    private static readonly PasswordHash Another = new("$argon2id$another");

    [Test]
    public async Task Subject_NeedsNoEmail_NoPasswordAndNoName()
    {
        var subject = Subject.Create(SubjectId.New(), Fixtures.Noon);

        await Assert.That(subject.Account).IsNull();
        await Assert.That(subject.Password).IsNull();
        await Assert.That(subject.Acceptances).IsEmpty();
    }

    [Test]
    public async Task PersonWhoGaveTheCode_HasWhatTheyRegisteredWith_AndAcceptedWhenTheyRegistered()
    {
        var registration = Fixtures.Registration();

        var subject = Subject.Register(registration, Fixtures.Noon.AddMinutes(5));

        await Assert.That(subject.Id.Value).IsEqualTo(registration.Id.Value);
        await Assert.That(subject.Account!.Email).IsEqualTo(registration.Email);
        await Assert.That(subject.Account.GivenName).IsEqualTo(registration.GivenName);
        await Assert.That(subject.Account.Locale).IsEqualTo(registration.Locale);
        await Assert.That(subject.Password!.Hash).IsEqualTo(registration.PasswordHash);
        await Assert.That(subject.SessionsValidFrom).IsEqualTo(Fixtures.Noon.AddMinutes(5));
        await Assert
            .That(subject.Acceptances.Select(one => $"{one.Kind} {one.Version.Value} {one.AcceptedAt:HH:mm}"))
            .IsEquivalentTo(["Terms t-1 12:00", "Privacy p-1 12:00"]);
    }

    [Test]
    public async Task AnotherPassword_EndsEverySession_AndItsOwnerIsTold()
    {
        var subject = Subject.Register(Fixtures.Registration(), Fixtures.Noon);
        var later = Fixtures.Noon.AddHours(1);

        subject.ChangePassword(Another, later);

        await Assert.That(subject.Password!.Hash).IsEqualTo(Another);
        await Assert.That(subject.Password.ChangedAt).IsEqualTo(later);
        await Assert.That(subject.SessionsValidFrom).IsEqualTo(later);
        await Assert.That(subject.DomainEvents.OfType<PasswordChanged>().Single().SubjectId).IsEqualTo(subject.Id);
    }

    [Test]
    public async Task PasswordReset_EndsEverySession_AndTellsNobodyByMail()
    {
        var subject = Subject.Register(Fixtures.Registration(), Fixtures.Noon);

        subject.ResetPassword(Another, Fixtures.Noon.AddMinutes(2));

        await Assert.That(subject.Password!.Hash).IsEqualTo(Another);
        await Assert.That(subject.SessionsValidFrom).IsEqualTo(Fixtures.Noon.AddMinutes(2));
        await Assert.That(subject.DomainEvents.OfType<PasswordChanged>()).IsEmpty();
    }

    [Test]
    public async Task AccountThatIsGivenBack_HasItsAddress_AndNothingOfWhoeverTookIt()
    {
        var subject = Subject.Register(Fixtures.Registration(), Fixtures.Noon);
        subject.MoveTo(Email.Create("thief@example.com").Value, Fixtures.Noon);

        subject.GiveBackTo(Fixtures.Martina.Email, Fixtures.Noon, Fixtures.Noon.AddDays(3));

        await Assert.That(subject.Account!.Email).IsEqualTo(Fixtures.Martina.Email);
        await Assert.That(subject.Password).IsNull();
        await Assert.That(subject.SessionsValidFrom).IsEqualTo(Fixtures.Noon.AddDays(3));
    }

    [Test]
    public async Task Acceptance_IsKeptOnce_WithTheMomentOfTheFirst()
    {
        var subject = Subject.Create(SubjectId.New(), Fixtures.Noon);

        subject.Accept(LegalDocumentKind.Terms, Fixtures.Martina.Terms, Fixtures.Noon);
        subject.Accept(LegalDocumentKind.Terms, Fixtures.Martina.Terms, Fixtures.Noon.AddDays(1));
        subject.Accept(LegalDocumentKind.Privacy, Fixtures.Martina.Privacy, Fixtures.Noon.AddDays(1));

        await Assert
            .That(subject.Acceptances.Select(one => $"{one.Kind} {one.AcceptedAt:dd}"))
            .IsEquivalentTo(["Terms 21", "Privacy 22"]);
        await Assert.That(subject.DomainEvents.OfType<LegalDocumentAccepted>().Count()).IsEqualTo(2);
    }

    [Test]
    public async Task Description_ChangesOnlyWhatIsGiven()
    {
        var subject = Subject.Register(Fixtures.Registration(), Fixtures.Noon);
        var account = subject.Account!;
        var gomez = PersonName.Create("Gómez").Value;

        subject.Describe(givenName: null, FamilyNameChange.To(gomez), locale: null, Fixtures.Noon);
        await Assert.That(account.FamilyName).IsEqualTo(gomez);
        await Assert.That(account.GivenName).IsEqualTo(Fixtures.Martina.GivenName);

        subject.Describe(
            PersonName.Create("Tina").Value,
            FamilyNameChange.None,
            Locale.Create("en").Value,
            Fixtures.Noon
        );
        await Assert.That(account.FamilyName).IsEqualTo(gomez);
        await Assert.That(account.GivenName!.Value).IsEqualTo("Tina");
        await Assert.That(account.Locale.Value).IsEqualTo("en");

        subject.Describe(givenName: null, FamilyNameChange.Remove, locale: null, Fixtures.Noon);
        await Assert.That(account.FamilyName).IsNull();

        // What changes nothing is nothing to tell.
        subject.Describe(PersonName.Create("Tina").Value, FamilyNameChange.None, locale: null, Fixtures.Noon);
        await Assert.That(subject.DomainEvents.OfType<ProfileChanged>().Count()).IsEqualTo(3);
    }

    [Test]
    public async Task PersonWithNoPassword_GetsOne_WithAReset()
    {
        var subject = Subject.Create(SubjectId.New(), Fixtures.Noon);

        subject.ResetPassword(Another, Fixtures.Noon.AddMinutes(1));

        await Assert.That(subject.Password!.Hash).IsEqualTo(Another);
    }
}
