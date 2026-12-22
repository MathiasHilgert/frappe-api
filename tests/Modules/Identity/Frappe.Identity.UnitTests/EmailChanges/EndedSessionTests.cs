using Frappe.Identity.Application.EmailChanges.ConfirmEmailChange;
using Frappe.Identity.Application.EmailChanges.RequestEmailChange;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.EmailChanges;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Identity.UnitTests.EmailChanges;

/// <summary>The owner recovers the account while a request of a session that was in it goes on.</summary>
public sealed class EndedSessionTests
{
    private static readonly Email Theirs = Email.Create("thief@example.com").Value;

    [Test]
    [Arguments(false, true)]
    [Arguments(true, false)]
    public async Task SessionThatEnded_MovesNoAccount(bool ended, bool moves)
    {
        World world = new(ended);

        var moved = await new MoveAccountHandler(world, world, world.Time).Handle(
            new(world.Subject.Id, world.Session.Id, Theirs),
            CancellationToken.None
        );

        await Assert.That(moved.IsSuccess).IsEqualTo(moves);
        await Assert.That(world.Subject.Account!.Email == Theirs).IsEqualTo(moves);
        if (ended)
            await Assert.That(moved.Error.Code).IsEqualTo(SessionErrors.NotFoundCode);
    }

    [Test]
    [Arguments(false, 1)]
    [Arguments(true, 0)]
    public async Task SessionThatEnded_AsksForNoChange(bool ended, int asked)
    {
        World world = new(ended);

        var response = await new RequestEmailChangeHandler(
            world,
            world,
            world,
            world,
            world,
            world,
            world,
            world.Time
        ).Handle(new(Theirs), CancellationToken.None);

        await Assert.That(response.IsSuccess).IsEqualTo(!ended);
        await Assert.That(world.Changes.Count).IsEqualTo(asked);
    }

    private sealed class World
        : ISubjectRepository,
            ISessionRepository,
            IEmailChangeRepository,
            ICodeAllowance,
            IOncePerRun,
            IAfterCommit,
            ICurrentPrincipal
    {
        public World(bool ended)
        {
            Session = Session.Open(
                Domain.Sessions.SessionId.New(),
                Subject.Id,
                SignInMethod.Password,
                SessionToken.New(),
                device: null,
                Fixtures.Noon
            );
            if (ended)
                Subject.ChangePassword(new("$argon2id$hers"), Fixtures.Noon.AddMinutes(1));
        }

        public Subject Subject { get; } = Subject.Register(Fixtures.Registration(), Fixtures.Noon);

        public Session Session { get; }

        public List<EmailChange> Changes { get; } = [];

        public FakeTimeProvider Time { get; } = new(Fixtures.Noon.AddHours(1));

        public PrincipalKind Kind => PrincipalKind.User;

        public Actor Actor => Actor.Of(Kind, SubjectId);

        public string? SubjectId => Subject.Id.Value.ToString("D");

        public string? SessionId => Session.Id.Value.ToString("D");

        public DateTimeOffset? ProvenAt => Session.ProvenAt;

        public TenantId? TenantId => null;

        public Task<Subject?> GetHeldAsync(SubjectId id, CancellationToken cancellationToken) =>
            Task.FromResult<Subject?>(Subject);

        public Task<Session?> GetAsync(SessionId id, CancellationToken cancellationToken) =>
            Task.FromResult<Session?>(Session);

        public Task<EmailChange?> GetAsync(EmailChangeId id, CancellationToken cancellationToken) =>
            Task.FromResult<EmailChange?>(null);

        public void Add(EmailChange change) => Changes.Add(change);

        public Task<TimeSpan?> TakeAsync(Email address, CancellationToken cancellationToken) =>
            Task.FromResult<TimeSpan?>(null);

        public ValueTask<T> RunAsync<T>(
            string name,
            Func<CancellationToken, ValueTask<T>> work,
            CancellationToken cancellationToken
        )
        {
            ArgumentNullException.ThrowIfNull(work);
            return work(cancellationToken);
        }

        public void Run(Action action) { }

        public ValueTask RunAsync(Func<CancellationToken, ValueTask> action, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Subject?> GetAsync(SubjectId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Subject?> FindByEmailAsync(Email email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Subject?> FindHeldByEmailAsync(Email email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<KeptPassword?> FindPasswordAsync(Email email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Add(Subject subject) => throw new NotSupportedException();

        public Task<Session?> GetAsync(SubjectId subject, SessionId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Add(Session session) => throw new NotSupportedException();

        public Task<bool> RemoveAsync(SubjectId subject, SessionId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task RemoveAllAsync(SubjectId subject, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task RemoveOthersAsync(SubjectId subject, SessionId kept, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<EmailChange?> GetAsync(SubjectId subject, EmailChangeId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<EmailChange?> FindByPreviousAsync(
            Email previous,
            DateTimeOffset after,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task<EmailChange?> GetHeldAsync(
            SubjectId subject,
            EmailChangeId id,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public Task RemovePendingAsync(SubjectId subject, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task RemovePendingAsync(SubjectId subject, EmailChangeId kept, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
