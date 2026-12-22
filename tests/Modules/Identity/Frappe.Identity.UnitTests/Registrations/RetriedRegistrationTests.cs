using Frappe.Identity.Application.Legal;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Registrations.Register;
using Frappe.Identity.Application.Registrations.SendRegistrationCode;
using Frappe.Identity.Domain.Legal;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;
using Frappe.Platform.Application.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Identity.UnitTests.Registrations;

/// <summary>The platform runs a request twice when it loses the connection. The address has one code left.</summary>
public sealed class RetriedRegistrationTests
{
    [Test]
    public async Task RegistrationWhoseCommitLanded_IsAnsweredAgain_AndNotMadeAgain()
    {
        World world = new();
        StartRegistrationHandler handler = new(world, world, world, world, world, world.Time);
        StartRegistration command = new(Fixtures.Martina, new PasswordHash("$argon2id$hash"));

        var lost = await handler.Handle(command, CancellationToken.None);
        var answered = await handler.Handle(command, CancellationToken.None);

        await Assert.That(answered.Value).IsEqualTo(lost.Value);
        await Assert.That(world.Kept.Count).IsEqualTo(1);
    }

    [Test]
    public async Task RegistrationWhoseCommitLanded_IsAnsweredAgain_ThoughTheTermsChangedMeanwhile()
    {
        World world = new();
        StartRegistrationHandler handler = new(world, world, world, world, world, world.Time);
        StartRegistration command = new(Fixtures.Martina, new PasswordHash("$argon2id$hash"));

        var lost = await handler.Handle(command, CancellationToken.None);
        world.Terms = DocumentVersion.Create("another").Value;
        var answered = await handler.Handle(command, CancellationToken.None);
        World late = new() { Terms = world.Terms };
        var outdated = await new StartRegistrationHandler(late, late, late, late, late, late.Time).Handle(
            command,
            CancellationToken.None
        );

        await Assert.That(answered.Value).IsEqualTo(lost.Value);
        await Assert.That(world.Kept.Count).IsEqualTo(1);
        await Assert.That(outdated.Error.Code).IsEqualTo(LegalErrors.OutdatedCode);
    }

    [Test]
    public async Task RegistrationThatWasRolledBack_IsMade_WithTheCodeItAlreadyTook()
    {
        World world = new();
        StartRegistrationHandler handler = new(world, world, world, world, world, world.Time);
        StartRegistration command = new(Fixtures.Martina, new PasswordHash("$argon2id$hash"));

        var lost = await handler.Handle(command, CancellationToken.None);
        world.Kept.Clear();
        var answered = await handler.Handle(command, CancellationToken.None);

        await Assert.That(lost.IsSuccess).IsTrue();
        await Assert.That(answered.IsSuccess).IsTrue();
        await Assert.That(world.Kept.Count).IsEqualTo(1);
    }

    [Test]
    public async Task CodeThatWasRolledBack_IsSent_WithTheOneItAlreadyTook()
    {
        World world = new();
        SendRegistrationCodeHandler handler = new(world, world, world, world, world.Time);
        var registration = world.Keep();
        world.Time.Advance(TimeSpan.FromMinutes(2));

        var lost = await handler.Handle(new(registration.Id), CancellationToken.None);
        world.Kept.Clear();
        registration = world.Keep(registration.Id);
        var answered = await handler.Handle(new(registration.Id), CancellationToken.None);

        await Assert.That(lost.IsSuccess).IsTrue();
        await Assert.That(answered.IsSuccess).IsTrue();
    }

    [Test]
    public async Task CodeWhoseCommitLanded_IsAnsweredAgain_AndNotToldToWait()
    {
        World world = new();
        SendRegistrationCodeHandler handler = new(world, world, world, world, world.Time);
        var registration = world.Keep();
        world.Time.Advance(TimeSpan.FromMinutes(2));

        var lost = await handler.Handle(new(registration.Id), CancellationToken.None);
        var answered = await handler.Handle(new(registration.Id), CancellationToken.None);

        await Assert.That(answered.Value).IsEqualTo(lost.Value);
        await Assert.That(registration.DomainEvents.Count).IsEqualTo(2);
    }

    private sealed class World
        : IRegistrationRepository,
            ICurrentLegalDocuments,
            ICodeAllowance,
            IOncePerRun,
            IAfterCommit
    {
        private readonly Dictionary<string, object?> _done = new(StringComparer.Ordinal);
        private int _codesLeft = 1;

        public FakeTimeProvider Time { get; } = new(Fixtures.Noon);

        public List<Registration> Kept { get; } = [];

        public DocumentVersion Terms { get; set; } = Fixtures.Martina.Terms;

        public Registration Keep(RegistrationId? id = null)
        {
            var registration = Registration.Start(
                id ?? RegistrationId.New(),
                Fixtures.Martina,
                new PasswordHash("$argon2id$hash"),
                Fixtures.Noon
            );
            Kept.Add(registration);
            return registration;
        }

        public Task<Registration?> GetAsync(RegistrationId id, CancellationToken cancellationToken) =>
            Task.FromResult(Kept.SingleOrDefault(one => one.Id == id));

        public Task<Registration?> GetHeldAsync(RegistrationId id, CancellationToken cancellationToken) =>
            GetAsync(id, cancellationToken);

        public void Add(Registration registration) => Kept.Add(registration);

        public Task<IReadOnlyList<CurrentLegalDocument>> ListAsync(
            DateTimeOffset now,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult<IReadOnlyList<CurrentLegalDocument>>([
                new(LegalDocumentKind.Terms, Terms, Fixtures.Noon),
                new(LegalDocumentKind.Privacy, Fixtures.Martina.Privacy, Fixtures.Noon),
            ]);

        public Task<TimeSpan?> TakeAsync(Email address, CancellationToken cancellationToken) =>
            Task.FromResult<TimeSpan?>(_codesLeft-- > 0 ? null : TimeSpan.FromMinutes(1));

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

        public void Run(Action action) { }

        public ValueTask RunAsync(Func<CancellationToken, ValueTask> action, CancellationToken cancellationToken) =>
            ValueTask.CompletedTask;
    }
}
