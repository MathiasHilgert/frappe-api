using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;

namespace Frappe.Identity.UnitTests.Sessions;

public sealed class SessionTests
{
    [Test]
    public async Task Session_EndsAfterAWeekWithoutUse_AndAfterAMonthAnyway()
    {
        var session = Session.Open(
            SessionId.New(),
            SubjectId.New(),
            SignInMethod.EmailCode,
            SessionToken.New(),
            device: null,
            Fixtures.Noon
        );

        await Assert.That(session.IdleExpiresAt).IsEqualTo(Fixtures.Noon.AddDays(7));
        await Assert.That(session.AbsoluteExpiresAt).IsEqualTo(Fixtures.Noon.AddDays(30));
        await Assert.That(session.ProvenAt).IsEqualTo(Fixtures.Noon);
    }

    [Test]
    public async Task Proof_OnlyMovesForward()
    {
        var session = Session.Open(
            SessionId.New(),
            SubjectId.New(),
            SignInMethod.Password,
            SessionToken.New(),
            device: null,
            Fixtures.Noon
        );

        session.Prove(Fixtures.Noon.AddMinutes(10));
        session.Prove(Fixtures.Noon.AddMinutes(5));

        await Assert.That(session.ProvenAt).IsEqualTo(Fixtures.Noon.AddMinutes(10));
        await Assert.That(session.OpenedAt).IsEqualTo(Fixtures.Noon);
    }

    [Test]
    public async Task Session_IsNoLongerOfASubject_WhoEndedThemAllAfterItsLastProof()
    {
        var subject = Subject.Register(Fixtures.Registration(), Fixtures.Noon);
        var session = Session.Open(
            SessionId.New(),
            subject.Id,
            SignInMethod.Password,
            SessionToken.New(),
            device: null,
            Fixtures.Noon
        );

        await Assert.That(session.IsStillOf(subject)).IsTrue();
        await Assert.That(session.IsStillOf(Subject.Create(SubjectId.New(), Fixtures.Noon))).IsFalse();

        subject.ChangePassword(new("$argon2id$another"), Fixtures.Noon.AddMinutes(1));

        await Assert.That(session.IsStillOf(subject)).IsFalse();
    }

    [Test]
    public async Task Token_IsLongAndNew_AndOnlyItsHashIsKept()
    {
        var token = SessionToken.New();
        var session = Session.Open(
            SessionId.New(),
            SubjectId.New(),
            SignInMethod.EmailCode,
            token,
            device: null,
            Fixtures.Noon
        );

        await Assert.That(token.Value.Length).IsEqualTo(43);
        await Assert.That(SessionToken.New().Value).IsNotEqualTo(token.Value);
        await Assert.That(session.TokenHash).IsEquivalentTo(token.Hash());
        await Assert.That(token.ToString()).IsEqualTo("***");
    }

    [Test]
    [Arguments("Chrome, Windows", "Chrome, Windows")]
    [Arguments(" ", null)]
    [Arguments(null, null)]
    public async Task Device_IsWhatTheRequestSaysOfIt(string? said, string? device) =>
        await Assert.That(DeviceName.Of(said)?.Value).IsEqualTo(device);
}
