using Frappe.Businesses.Application.Mails;
using Frappe.Businesses.Application.Ports;
using Frappe.Businesses.Application.Transfers.MailOwnershipTransferDeclined;
using Frappe.Businesses.Application.Transfers.MailOwnershipTransferOffered;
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

/// <summary>The mails of an offer may wait in a queue, while it ends and another one is made.</summary>
public sealed class OwnershipTransferComposersTests
{
    [Test]
    public async Task OfferThatWaits_IsToldToBoth()
    {
        World world = new() { Offer = OfferUntil(BusinessBuilder.Now.AddMinutes(1)) };

        var offered = await world.OfferedAsync(world.Offer!.Id);
        var sent = await world.SentAsync(world.Offer!.Id);

        await Assert.That(offered!.To).IsEqualTo(new EmailRecipient("martin@example.com"));
        await Assert.That(sent!.To).IsEqualTo(new EmailRecipient("juana@example.com"));
        await Assert.That(sent.Subject).IsEqualTo("Ofreciste dejar La Esquina a cargo de Martín Gómez");
        await Assert.That(sent.Text).Contains($"https://console.test/businesses/{World.Id.Value}/ownership-transfer");
    }

    [Test]
    public async Task OfferThatIsOver_IsNotTold()
    {
        World withdrawn = new();
        World expired = new() { Offer = OfferUntil(BusinessBuilder.Now) };

        await Assert.That(await withdrawn.OfferedAsync(OwnershipTransferOfferId.New())).IsNull();
        await Assert.That(await withdrawn.SentAsync(OwnershipTransferOfferId.New())).IsNull();
        await Assert.That(await expired.OfferedAsync(expired.Offer!.Id)).IsNull();
        await Assert.That(await expired.SentAsync(expired.Offer!.Id)).IsNull();
    }

    /// <summary>It was taken back and made again to the same person: the second one has mails of its own.</summary>
    [Test]
    public async Task OfferThatWasReplaced_IsNotToldAsIfItWereTheNextOne()
    {
        World world = new() { Offer = OfferUntil(BusinessBuilder.Now.AddDays(7)) };
        var replaced = OwnershipTransferOfferId.New();

        await Assert.That(await world.OfferedAsync(replaced)).IsNull();
        await Assert.That(await world.SentAsync(replaced)).IsNull();
    }

    /// <summary>The mail says that the business is still theirs.</summary>
    [Test]
    public async Task OfferThatWasDeclined_IsToldToWhoeverMadeIt_WhileTheyHaveTheBusiness()
    {
        World world = new();

        var told = await world.DeclinedAsync();
        world.PrimaryOwner = World.Chosen;

        await Assert.That(told!.To).IsEqualTo(new EmailRecipient("juana@example.com"));
        await Assert.That(await world.DeclinedAsync()).IsNull();
    }

    private static OwnershipTransferOffer OfferUntil(DateTimeOffset expiresAt) =>
        new(OwnershipTransferOfferId.New(), World.Chosen, expiresAt);

    private sealed class World : IIdentityFacade, IMailedBusinesses
    {
        public static readonly BusinessId Id = BusinessId.New();
        public static readonly PersonId Chosen = new(Guid.CreateVersion7());
        private static readonly PersonId Juana = new(Guid.CreateVersion7());

        private static readonly TestPrincipal Caller = new(
            PrincipalKind.System,
            SubjectId: null,
            new(Id.Value),
            new HashSet<string>(StringComparer.Ordinal)
        );

        private static readonly ConsoleLinks Links = new(
            Options.Create(new ConsoleOptions { Address = new("https://console.test/") })
        );

        private readonly FakeTimeProvider _time = new(BusinessBuilder.Now);

        /// <summary>The offer that the business has when the mail is about to leave.</summary>
        public OwnershipTransferOffer? Offer { get; init; }

        /// <summary>Whoever has the business by then.</summary>
        public PersonId PrimaryOwner { get; set; } = Juana;

        private OwnerMails Mails => new(this, this, Caller);

        public async Task<Notification?> OfferedAsync(OwnershipTransferOfferId offer) =>
            (
                await new OwnershipTransferOfferedComposer(Mails, Links, Caller, _time).ComposeAsync(
                    new(offer.Value, Juana.Value, Chosen.Value),
                    CancellationToken.None
                )
            ).Value;

        public async Task<Notification?> SentAsync(OwnershipTransferOfferId offer) =>
            (
                await new OwnershipTransferOfferSentComposer(Mails, Links, Caller, _time).ComposeAsync(
                    new(offer.Value, Juana.Value, Chosen.Value),
                    CancellationToken.None
                )
            ).Value;

        public async Task<Notification?> DeclinedAsync() =>
            (
                await new OwnershipTransferDeclinedComposer(Mails, Links, Caller).ComposeAsync(
                    new(Juana.Value, Chosen.Value),
                    CancellationToken.None
                )
            ).Value;

        public Task<MailedBusiness?> FindAsync(BusinessId id, CancellationToken cancellationToken) =>
            Task.FromResult<MailedBusiness?>(
                BusinessBuilder.Mailed() with
                {
                    PrimaryOwnerId = PrimaryOwner,
                    TransferOffer = Offer,
                }
            );

        public ValueTask<Result<IReadOnlyList<IdentityPerson>>> ListPeopleAsync(
            IReadOnlyList<Guid> personIds,
            CancellationToken cancellationToken
        ) =>
            ValueTask.FromResult(
                Result.Of<IReadOnlyList<IdentityPerson>>([
                    new(Chosen.Value, "Martín", "Gómez", "martin@example.com", "es"),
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
