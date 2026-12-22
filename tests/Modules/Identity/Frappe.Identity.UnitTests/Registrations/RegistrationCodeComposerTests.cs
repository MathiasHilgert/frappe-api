using Frappe.Identity.Application.Ports;
using Frappe.Identity.Application.Registrations.MailRegistrationCode;
using Frappe.Identity.Domain.Registrations;
using Frappe.Identity.Domain.Subjects;
using Frappe.Identity.Infrastructure;
using Frappe.Identity.Infrastructure.Codes;
using Frappe.Identity.UnitTests.Codes;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Identity.UnitTests.Registrations;

/// <summary>Which codes are worth a mail, when it is written: a while may go by since somebody asked for it.</summary>
public sealed class RegistrationCodeComposerTests
{
    [Test]
    [Arguments(4, true)]
    [Arguments(5, false)]
    public async Task CodeWithNoTryLeft_IsNotSent(int tries, bool mailed)
    {
        World world = new();
        world.Try(tries);

        await Assert.That(await world.IsMailedAsync()).IsEqualTo(mailed);
    }

    [Test]
    public async Task OwnerOfTheAddress_IsToldAllTheSame_ForThatMailHasNoCode()
    {
        World world = new() { Owner = Subject.Register(Fixtures.Registration(), Fixtures.Noon), Waits = true };
        world.Try(5);

        await Assert.That(await world.IsMailedAsync()).IsTrue();
    }

    [Test]
    public async Task RegistrationThatWasUsed_SendsNoCode_ThoughItsAddressIsFreeAgain()
    {
        World world = new() { WasUsed = true };

        await Assert.That(await world.IsMailedAsync()).IsFalse();
    }

    [Test]
    [Arguments(false, true)]
    [Arguments(true, false)]
    public async Task AddressThatWaitsForItsWrongCodes_IsSentNone(bool waits, bool mailed)
    {
        World world = new() { Waits = waits };

        await Assert.That(await world.IsMailedAsync()).IsEqualTo(mailed);
    }

    private sealed class World : IRegistrationRepository, ISubjectRepository
    {
        private static readonly IOptions<IdentityOptions> Options = Microsoft.Extensions.Options.Options.Create(
            new IdentityOptions
            {
                CodeKey = Convert.ToBase64String(new byte[32]),
                Console = new Uri("https://console.frappe.test/"),
            }
        );

        private readonly Registration _registration = Fixtures.Registration();

        public Subject? Owner { get; init; }

        public bool WasUsed { get; init; }

        public bool Waits { get; init; }

        public void Try(int times)
        {
            for (var index = 0; index < times; index++)
            {
                if (_registration.CountTry(Guid.NewGuid(), Fixtures.Noon).IsFailure)
                    throw new InvalidOperationException("A try was refused.");
            }
        }

        public async Task<bool> IsMailedAsync()
        {
            var composed = await new RegistrationCodeComposer(
                this,
                this,
                new KeyedCodes(Options),
                new WaitingAddress(Waits),
                new ConsoleLinks(Options),
                new FakeTimeProvider(Fixtures.Noon.AddMinutes(1))
            ).ComposeAsync(new(_registration.Id.Value), CancellationToken.None);
            return composed.Value is not null;
        }

        public Task<Registration?> GetAsync(RegistrationId id, CancellationToken cancellationToken) =>
            Task.FromResult<Registration?>(_registration);

        public Task<Subject?> FindByEmailAsync(Email email, CancellationToken cancellationToken) =>
            Task.FromResult(Owner);

        public Task<Registration?> GetHeldAsync(RegistrationId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Subject?> GetAsync(SubjectId id, CancellationToken cancellationToken) =>
            Task.FromResult(
                WasUsed && id.Value == _registration.Id.Value ? Subject.Register(_registration, Fixtures.Noon) : null
            );

        public Task<Subject?> FindHeldByEmailAsync(Email email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<Subject?> GetHeldAsync(SubjectId id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<KeptPassword?> FindPasswordAsync(Email email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void Add(Registration registration) => throw new NotSupportedException();

        public void Add(Subject subject) => throw new NotSupportedException();
    }
}
