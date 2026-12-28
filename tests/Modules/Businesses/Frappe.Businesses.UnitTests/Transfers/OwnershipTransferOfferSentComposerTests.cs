using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Transfers.MailOwnershipTransferOfferSent;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Businesses.Infrastructure;
using Frappe.Identity.Contracts;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Notifications;
using Frappe.Platform.Modules;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace Frappe.Businesses.UnitTests.Transfers;

/// <summary>The mail may wait in a queue, while the offer it warns about ends.</summary>
public sealed class OwnershipTransferOfferSentComposerTests
{
    [Test]
    public async Task OfferThatWaits_IsToldToWhoeverMadeIt()
    {
        World world = new();

        var mail = await world.ComposeAsync(new(world.Martin, BusinessBuilder.Now.AddMinutes(1)));

        await Assert.That(mail!.To).IsEqualTo(new EmailRecipient("juana@example.com"));
        await Assert.That(mail.Subject).IsEqualTo("Ofreciste dejar La Esquina a cargo de Martín Gómez");
        await Assert.That(mail.Text).Contains($"https://console.test/businesses/{World.Id.Value}/ownership-transfer");
    }

    [Test]
    public async Task OfferThatIsOver_IsNotTold()
    {
        World world = new();

        var withdrawn = await world.ComposeAsync(offer: null);
        var expired = await world.ComposeAsync(new(world.Martin, BusinessBuilder.Now));
        var toAnother = await world.ComposeAsync(new(new(Guid.CreateVersion7()), BusinessBuilder.Now.AddDays(7)));

        await Assert.That(withdrawn).IsNull();
        await Assert.That(expired).IsNull();
        await Assert.That(toAnother).IsNull();
    }

    private sealed class World : IIdentityFacade, IMailedBusinesses
    {
        public static readonly BusinessId Id = BusinessId.New();
        private static readonly PersonId Juana = new(Guid.CreateVersion7());
        private OwnershipTransferOffer? _offer;

        public PersonId Martin { get; } = new(Guid.CreateVersion7());

        /// <summary>The mail as it would leave, when that is the offer the business has by then.</summary>
        public async Task<Notification?> ComposeAsync(OwnershipTransferOffer? offer)
        {
            _offer = offer;
            TestPrincipal caller = new(
                PrincipalKind.System,
                SubjectId: null,
                new(Id.Value),
                new HashSet<string>(StringComparer.Ordinal)
            );
            var composed = await new OwnershipTransferOfferSentComposer(
                new(this, this, caller),
                new ConsoleLinks(Options.Create(new ConsoleOptions { Address = new("https://console.test/") })),
                caller,
                new FakeTimeProvider(BusinessBuilder.Now)
            ).ComposeAsync(new(Juana.Value, Martin.Value), CancellationToken.None);
            return composed.Value;
        }

        public Task<MailedBusiness?> FindAsync(BusinessId id, CancellationToken cancellationToken) =>
            Task.FromResult<MailedBusiness?>(BusinessBuilder.Mailed() with { TransferOffer = _offer });

        public ValueTask<Result<IReadOnlyList<IdentityPerson>>> ListPeopleAsync(
            IReadOnlyList<Guid> personIds,
            CancellationToken cancellationToken
        ) =>
            ValueTask.FromResult(
                Result.Of<IReadOnlyList<IdentityPerson>>([
                    new(Martin.Value, "Martín", "Gómez", "martin@example.com", "es"),
                    new(Juana.Value, "Juana", "Pérez", "juana@example.com", "es"),
                ])
            );

        public ValueTask<Result<bool>> HasAccountAsync(string email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<Result<string?>> FindLanguageAsync(string email, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<Result<IReadOnlyList<AccountTakeover>>> ListTakeoversAsync(
            Guid personId,
            CancellationToken cancellationToken
        ) => throw new NotSupportedException();
    }
}
