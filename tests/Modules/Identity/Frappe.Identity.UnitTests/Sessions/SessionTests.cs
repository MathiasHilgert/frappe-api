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
    [Arguments(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36",
        "Chrome, Windows"
    )]
    [Arguments(
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36 Edg/143.0.0.0",
        "Edge, Windows"
    )]
    [Arguments(
        "Mozilla/5.0 (iPhone; CPU iPhone OS 19_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/19.1 Mobile/15E148 Safari/604.1",
        "Safari, iPhone"
    )]
    [Arguments("Mozilla/5.0 (X11; Linux x86_64; rv:146.0) Gecko/20100101 Firefox/146.0", "Firefox, Linux")]
    [Arguments(
        "Mozilla/5.0 (Linux; Android 16) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/29.0 Chrome/143.0.0.0 Mobile Safari/537.36",
        "Samsung Internet, Android"
    )]
    [Arguments("something on Linux", "Linux")]
    [Arguments("curl/8.17.0", null)]
    [Arguments("", null)]
    [Arguments(null, null)]
    public async Task Device_IsSaidAsItsOwnerWould(string? userAgent, string? device) =>
        await Assert.That(DeviceName.Of(userAgent)?.Value).IsEqualTo(device);
}
