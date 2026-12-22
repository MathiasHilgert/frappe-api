using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.UnitTests.Subjects;

public sealed class SubjectTests
{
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
}
