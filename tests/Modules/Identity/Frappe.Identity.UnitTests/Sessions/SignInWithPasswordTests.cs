using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Sessions;
using Frappe.Identity.Application.Sessions.SignInWithPassword;
using Frappe.Identity.Domain.Sessions;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Identity.UnitTests.Sessions;

/// <summary>What happens around the check of a password, which takes long enough for the world to change.</summary>
public sealed class SignInWithPasswordTests
{
    [Test]
    public async Task AccountMadeWhileTheRequestBegins_GetsASessionThatWorks()
    {
        World world = new();
        world.Time.SetUtcNow(Fixtures.Noon.AddSeconds(1));
        world.Reading = () =>
        {
            world.Time.Advance(TimeSpan.FromSeconds(1));
            world.Subject = Subject.Register(Fixtures.Registration(), world.Time.GetUtcNow());
        };

        var opened = await world.SignInAsync();

        await Assert.That(opened.IsSuccess).IsTrue();
        await Assert.That(world.Sessions.Single().OpenedAt).IsGreaterThanOrEqualTo(world.Subject.SessionsValidFrom);
    }

    [Test]
    public async Task PasswordThatChangesWhileItIsChecked_OpensNothing()
    {
        World world = new();
        world.Checking = () =>
        {
            world.Time.Advance(TimeSpan.FromSeconds(3));
            world.Subject.ChangePassword(new("$argon2id$another"), world.Time.GetUtcNow());
        };

        var opened = await world.SignInAsync();

        await Assert.That(opened.Error.Code).IsEqualTo(SessionErrors.RejectedCode);
        await Assert.That(world.Sessions).IsEmpty();
    }

    [Test]
    public async Task HashMadeInAnOlderWay_IsKeptAsItIsMadeToday()
    {
        World world = new() { Verdict = new(IsRight: true, new("$argon2id$today")) };

        var opened = await world.SignInAsync();

        await Assert.That(opened.IsSuccess).IsTrue();
        await Assert.That(world.Subject.Password!.Hash.Value).IsEqualTo("$argon2id$today");
        await Assert.That(world.Forgotten).IsEqualTo(1);
    }

    [Test]
    public async Task AddressWithNoAccount_IsCheckedToo_AndCountsAsAFailure()
    {
        World world = new() { Verdict = new(IsRight: false) };

        var rejected = await world.SignInAsync("eva@example.com");

        await Assert.That(rejected.Error.Code).IsEqualTo(SessionErrors.RejectedCode);
        await Assert.That(world.Checked).IsEquivalentTo(new PasswordHash?[] { null });
        await Assert.That(world.Forgotten).IsEqualTo(0);
    }

    [Test]
    public async Task PlaceThatFailedTooMuch_WaitsAndItsPasswordIsNotEvenChecked()
    {
        World world = new() { Wait = TimeSpan.FromMinutes(4) };

        var refused = await world.SignInAsync();

        await Assert.That(refused.Error.Kind).IsEqualTo(ErrorKind.TooSoon);
        await Assert.That(refused.Error.RetryAfter).IsEqualTo(TimeSpan.FromMinutes(4));
        await Assert.That(world.Checked).IsEmpty();
    }

    [Test]
    public async Task Audit_IsToldWhichAccountWasTried_AndWhoItWasOnlyOnceTheyProvedIt()
    {
        World wrong = new() { Verdict = new(IsRight: false) };
        World waiting = new() { Wait = TimeSpan.FromMinutes(4) };
        World nobody = new() { Verdict = new(IsRight: false) };
        World right = new();

        Result<SessionResponse>[] answers =
        [
            await wrong.SignInAsync(),
            await waiting.SignInAsync(),
            await nobody.SignInAsync("eva@example.com"),
            await right.SignInAsync(),
        ];

        await Assert.That(answers.Count(answer => answer.IsSuccess)).IsEqualTo(1);
        await Assert.That(wrong.Tried.Single()).IsEqualTo($"Subject:{wrong.Subject.Id.Value}");
        await Assert.That(waiting.Tried.Single()).IsEqualTo($"Subject:{waiting.Subject.Id.Value}");
        await Assert.That(nobody.Tried).IsEmpty();
        await Assert.That((Actor[])[.. wrong.Proved, .. waiting.Proved, .. nobody.Proved]).IsEmpty();
        await Assert
            .That(right.Proved.Single())
            .IsEqualTo(Actor.Person(right.Subject.Id.Value.ToString("D"), "Martina"));
    }

    [Test]
    public async Task RequestThatRunsAgain_CountsOnce_AndGivesTheSameSession()
    {
        World world = new();

        var lost = await world.SignInAsync();
        var answered = await world.SignInAsync();

        await Assert.That(answered.Value).IsEqualTo(lost.Value);
        await Assert.That(world.Sessions.Count).IsEqualTo(1);
        await Assert.That(world.Counted).IsEqualTo(1);
    }

    private sealed class World
        : ISignInFailures,
            IPasswordHasher,
            IUnitOfWorkScope,
            IOncePerRun,
            ISubjectRepository,
            ISessionRepository,
            IAuditNote
    {
        private readonly Dictionary<string, object?> _done = new(StringComparer.Ordinal);

        public Subject Subject { get; set; } = Subject.Register(Fixtures.Registration(), Fixtures.Noon);

        public FakeTimeProvider Time { get; } = new(Fixtures.Noon);

        public List<Session> Sessions { get; } = [];

        public List<PasswordHash?> Checked { get; } = [];

        public Action Reading { get; set; } = () => { };

        public Action Checking { get; set; } = () => { };

        public PasswordVerdict Verdict { get; init; } = new(IsRight: true);

        public TimeSpan? Wait { get; init; }

        public int Forgotten { get; private set; }

        public int Counted { get; private set; }

        /// <summary>The accounts the audit is told about.</summary>
        public List<string> Tried { get; } = [];

        /// <summary>Who the audit is told it was.</summary>
        public List<Actor> Proved { get; } = [];

        public async Task<Result<SessionResponse>> SignInAsync(string email = "martina@example.com")
        {
            SignInWithPasswordHandler handler = new(
                this,
                this,
                this,
                this,
                this,
                new KeepPasswordHandler(this),
                this,
                new SessionOpener(this, this, this, this, Time)
            );
            return await handler.Handle(
                new(Email.Create(email).Value, TypedPassword.Create("whatever").Value, Device: null, new("here")),
                CancellationToken.None
            );
        }

        public void About<TAggregate>(string id)
            where TAggregate : IAggregateRoot => Tried.Add($"{typeof(TAggregate).Name}:{id}");

        public void About(string kind, string id) => throw new NotSupportedException();

        public void FollowsARead() => throw new NotSupportedException();

        public void TriesToComeIn() => throw new NotSupportedException();

        public void ProvedToBe(Actor actor) => Proved.Add(actor);

        public Task<PasswordVerdict> VerifyAsync(
            PasswordHash? hash,
            TypedPassword typed,
            CancellationToken cancellationToken
        )
        {
            Checked.Add(hash);
            Checking();
            return Task.FromResult(Verdict);
        }

        public Task<TimeSpan?> CountAsync(Email address, Origin origin, CancellationToken cancellationToken)
        {
            Counted++;
            return Task.FromResult(Wait);
        }

        public Task ForgetAsync(Email address, Origin origin, CancellationToken cancellationToken)
        {
            Forgotten++;
            return Task.CompletedTask;
        }

        public ValueTask<T> RunAsync<T>(
            Func<CancellationToken, ValueTask<T>> work,
            bool writesInbox,
            CancellationToken cancellationToken
        )
            where T : IOutcome<T>
        {
            ArgumentNullException.ThrowIfNull(work);
            return work(cancellationToken);
        }

        public async ValueTask<T> RunAsync<T>(
            string name,
            Func<CancellationToken, ValueTask<T>> work,
            CancellationToken cancellationToken
        )
        {
            ArgumentNullException.ThrowIfNull(work);
            if (!_done.TryGetValue(name, out var before))
                _done[name] = before = await work(cancellationToken);

            return (T)before!;
        }

        public Task<Subject?> GetHeldAsync(SubjectId id, CancellationToken cancellationToken) =>
            Task.FromResult(id == Subject.Id ? Subject : null);

        public Task<KeptPassword?> FindPasswordAsync(Email email, CancellationToken cancellationToken)
        {
            Reading();
            return Task.FromResult(
                email == Subject.Account!.Email
                    ? new KeptPassword(Subject.Id, Subject.Password?.Hash, Subject.Password?.ChangedAt)
                    : null
            );
        }

        public Task<Session?> GetAsync(SessionId id, CancellationToken cancellationToken) =>
            Task.FromResult(Sessions.SingleOrDefault(session => session.Id == id));

        public void Add(Session session) => Sessions.Add(session);

        public Task<PasswordHash> HashAsync(NewPassword password, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Subject?> GetAsync(SubjectId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Subject?> FindHeldByEmailAsync(Email email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Session?> GetAsync(SubjectId subject, SessionId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Subject?> FindByEmailAsync(Email email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Add(Subject subject) => throw new NotSupportedException();

        public void Because(string reason) => throw new NotSupportedException();

        public Task<bool> RemoveAsync(SubjectId subject, SessionId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task RemoveAllAsync(SubjectId subject, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task RemoveOthersAsync(SubjectId subject, SessionId kept, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
