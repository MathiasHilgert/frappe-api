using Frappe.Identity.Application.PasswordResets.ConfirmPasswordReset;
using Frappe.Identity.Application.PasswordResets.MailPasswordResetCode;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Infrastructure;
using Frappe.Identity.Infrastructure.Codes;
using Frappe.Identity.UnitTests.Codes;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Identity.UnitTests.PasswordResets;

/// <summary>Which codes are worth a mail, when it is written: a while may go by since somebody asked for it.</summary>
public sealed class PasswordResetCodeComposerTests
{
    [Test]
    public async Task ResetThatWasUsed_SendsNoMoreCodes()
    {
        World world = new();
        var used = world.Ask();
        var reset = used.Use(world.Next());

        var again = used.SendCodeAgain(world.Next());
        var later = world.Ask();

        await Assert.That(reset.IsSuccess).IsTrue();
        await Assert.That(again.IsSuccess).IsTrue();
        await Assert.That(await world.IsMailedAsync(used)).IsFalse();
        await Assert.That(await world.IsMailedAsync(later)).IsTrue();
    }

    [Test]
    [Arguments(4, true)]
    [Arguments(5, false)]
    public async Task CodeWithNoTryLeft_IsNotSent(int tries, bool mailed)
    {
        World world = new();
        var asked = world.Ask();
        var counted = Enumerable.Range(0, tries).Count(_ => asked.CountTry(Guid.NewGuid(), Fixtures.Noon).IsSuccess);

        await Assert.That(counted).IsEqualTo(tries);
        await Assert.That(await world.IsMailedAsync(asked)).IsEqualTo(mailed);
    }

    [Test]
    public async Task ResetAskedForBeforeThePasswordChangedFromASession_SendsItsCode()
    {
        World world = new();
        var asked = world.Ask();
        world.Subject.ChangePassword(new("$argon2id$another"), world.Next());

        await Assert.That(await world.IsMailedAsync(asked)).IsTrue();
    }

    [Test]
    [Arguments(false, true)]
    [Arguments(true, false)]
    public async Task AddressThatWaitsForItsWrongCodes_IsSentNone(bool waits, bool mailed)
    {
        World world = new() { Waits = waits };

        await Assert.That(await world.IsMailedAsync(world.Ask())).IsEqualTo(mailed);
    }

    private sealed class World : IPasswordResetRepository, ISubjectRepository
    {
        private static readonly IOptions<IdentityOptions> Options = Microsoft.Extensions.Options.Options.Create(
            new IdentityOptions
            {
                CodeKey = Convert.ToBase64String(new byte[32]),
                Console = new Uri("https://console.frappe.test/"),
            }
        );

        private readonly List<PasswordReset> _resets = [];
        private readonly FakeTimeProvider _time = new(Fixtures.Noon);

        public Subject Subject { get; } = Subject.Register(Fixtures.Registration(), Fixtures.Noon);

        public bool Waits { get; init; }

        public DateTimeOffset Next()
        {
            _time.Advance(TimeSpan.FromMinutes(2));
            return _time.GetUtcNow();
        }

        public PasswordReset Ask()
        {
            var reset = PasswordReset.Request(PasswordResetId.New(), Fixtures.Martina.Email, Next());
            _resets.Add(reset);
            return reset;
        }

        public async Task<bool> IsMailedAsync(PasswordReset reset)
        {
            var composed = await new PasswordResetCodeComposer(
                this,
                this,
                new KeyedCodes(Options),
                new WaitingAddress(Waits),
                new ConsoleLinks(Options),
                _time
            ).ComposeAsync(new(reset.Id.Value), CancellationToken.None);
            return composed.Value is not null;
        }

        public Task<PasswordReset?> GetAsync(PasswordResetId id, CancellationToken cancellationToken) =>
            Task.FromResult(_resets.SingleOrDefault(one => one.Id == id));

        public Task<Subject?> FindByEmailAsync(Email email, CancellationToken cancellationToken) =>
            Task.FromResult(email == Subject.Account!.Email ? Subject : null);

        public Task<PasswordReset?> GetHeldAsync(PasswordResetId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ResetTarget?> FindTargetAsync(PasswordResetId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task CloseOthersAsync(
            Email address,
            PasswordResetId used,
            DateTimeOffset now,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();

        public void Add(PasswordReset reset) => throw new NotSupportedException();

        public void Add(Subject subject) => throw new NotSupportedException();

        public Task<Subject?> GetAsync(SubjectId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Subject?> GetHeldAsync(SubjectId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Subject?> FindHeldByEmailAsync(Email email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<KeptPassword?> FindPasswordAsync(Email email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
