using Frappe.Identity.Application.PasswordResets.MailPasswordResetCode;
using Frappe.Identity.Application.Ports;
using Frappe.Identity.Domain.PasswordResets;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Infrastructure;
using Frappe.Identity.Infrastructure.Codes;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Identity.UnitTests.PasswordResets;

/// <summary>Which codes are worth a mail, when it is written: a while may go by since somebody asked for it.</summary>
public sealed class PasswordResetCodeComposerTests
{
    [Test]
    public async Task ResetThatWasUsed_AndTheOnesAskedForBefore_SendNoMoreCodes()
    {
        World world = new();
        var older = world.Ask();
        var used = world.Ask();
        var reset = world.Subject.ResetPassword(used, new("$argon2id$another"), world.Next());
        var again = used.SendCodeAgain(world.Next());
        var olderAgain = older.SendCodeAgain(world.Next());
        var later = world.Ask();

        await Assert.That(new[] { reset, again, olderAgain }.All(one => one.IsSuccess)).IsTrue();
        await Assert.That(await world.IsMailedAsync(used)).IsFalse();
        await Assert.That(await world.IsMailedAsync(older)).IsFalse();
        await Assert.That(await world.IsMailedAsync(later)).IsTrue();
    }

    [Test]
    public async Task ResetAskedForBeforeThePasswordChangedFromASession_SendsItsCode()
    {
        World world = new();
        var asked = world.Ask();
        world.Subject.ChangePassword(new("$argon2id$another"), world.Next());

        await Assert.That(await world.IsMailedAsync(asked)).IsTrue();
        await Assert.That(world.Subject.ResetPassword(asked, new("$argon2id$hers"), world.Next()).IsSuccess).IsTrue();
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
                new ConsoleLinks(Options),
                _time
            ).ComposeAsync(new(reset.Id.Value), CancellationToken.None);
            return composed.Value is not null;
        }

        public Task<PasswordReset?> GetAsync(PasswordResetId id, CancellationToken cancellationToken) =>
            Task.FromResult(_resets.SingleOrDefault(one => one.Id == id));

        public Task<Subject?> FindByEmailAsync(Email email, CancellationToken cancellationToken) =>
            Task.FromResult(email == Subject.Account!.Email ? Subject : null);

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
