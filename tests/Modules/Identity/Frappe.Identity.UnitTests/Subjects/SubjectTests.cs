using Frappe.Identity.Domain.Codes;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Domain.Subjects.Events;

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
    public async Task PasswordReset_ChangesIt_Once()
    {
        var subject = Subject.Register(Fixtures.Registration(), Fixtures.Noon);
        var reset = PasswordReset.Request(PasswordResetId.New(), subject.Account!.Email!, Fixtures.Noon.AddMinutes(1));

        var first = subject.ResetPassword(reset, Another, Fixtures.Noon.AddMinutes(2));
        var again = subject.ResetPassword(reset, new("$argon2id$third"), Fixtures.Noon.AddMinutes(3));

        await Assert.That(first.IsSuccess).IsTrue();
        await Assert.That(again.Error.Code).IsEqualTo(CodeErrors.RejectedCode);
        await Assert.That(subject.Password!.Hash).IsEqualTo(Another);
        await Assert.That(subject.SessionsValidFrom).IsEqualTo(Fixtures.Noon.AddMinutes(2));
        await Assert.That(subject.DomainEvents.OfType<PasswordChanged>()).IsEmpty();
    }

    [Test]
    public async Task ResetTheOwnerAskedFor_SurvivesAChangeMadeFromASession()
    {
        var subject = Subject.Register(Fixtures.Registration(), Fixtures.Noon);
        var reset = PasswordReset.Request(PasswordResetId.New(), subject.Account!.Email!, Fixtures.Noon.AddMinutes(1));
        subject.ChangePassword(new("$argon2id$thief"), Fixtures.Noon.AddMinutes(2));

        var recovered = subject.ResetPassword(reset, Another, Fixtures.Noon.AddMinutes(3));

        await Assert.That(recovered.IsSuccess).IsTrue();
        await Assert.That(subject.Password!.Hash).IsEqualTo(Another);
    }

    [Test]
    public async Task PersonWithNoPassword_GetsOne_WithAReset()
    {
        var subject = Subject.Create(SubjectId.New(), Fixtures.Noon);
        var reset = PasswordReset.Request(PasswordResetId.New(), Fixtures.Martina.Email, Fixtures.Noon);

        var set = subject.ResetPassword(reset, Another, Fixtures.Noon.AddMinutes(1));

        await Assert.That(set.IsSuccess).IsTrue();
        await Assert.That(subject.Password!.Hash).IsEqualTo(Another);
    }
}
