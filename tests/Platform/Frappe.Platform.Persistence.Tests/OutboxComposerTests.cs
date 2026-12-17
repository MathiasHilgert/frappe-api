using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Contracts;
using Frappe.Platform.Domain;
using Frappe.Platform.Messaging;
using Frappe.Platform.Modules;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Triggers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>
/// The contract of a message decides whether it carries a tenant, and only an aggregate of no tenant publishes a
/// global event.
/// </summary>
public sealed class OutboxComposerTests
{
    private static readonly TenantId Tenant = new(Guid.Parse("0193b3a0-0000-7000-8000-00000000000a"));

    [Test]
    public async Task GlobalEvent_OfAGlobalAggregate_CarriesNoTenantAndNoLanguage_EvenInsideATenant()
    {
        var fare = new Fare(Guid.CreateVersion7());
        fare.Change();

        var entry = Compose(fare, Tenant).Single();

        await Assert.That(entry.Envelope.Type).IsEqualTo("frappe.platform.fare.changed.v1");
        await Assert.That(entry.Envelope.TenantId).IsNull();
        await Assert.That(entry.Envelope.Locale).IsNull();
        await Assert.That(entry.Envelope.AggregateId).IsEqualTo(fare.Id.ToString("D"));
    }

    [Test]
    public async Task GlobalEvent_OfATenantsAggregate_IsRefused()
    {
        var trip = new Trip(Guid.CreateVersion7());
        trip.Announce();

        var failure = await Assert.That(() => Compose(trip, Tenant)).Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("belongs to a tenant");
        await Assert.That(failure.Message).Contains(nameof(TripAnnouncedV1));
    }

    [Test]
    public async Task EventOfATenant_CarriesItsTenantAndTheLanguageOfTheWork()
    {
        var trip = new Trip(Guid.CreateVersion7());
        trip.Book();

        var entry = Compose(trip, Tenant).Single();

        await Assert.That(entry.Envelope.TenantId).IsEqualTo(Tenant);
        await Assert.That(entry.Envelope.Locale).IsEqualTo(Work.Spanish);
    }

    [Test]
    public async Task EventOfATenant_ProducedWithNoTenant_IsRefused()
    {
        var trip = new Trip(Guid.CreateVersion7());
        trip.Book();

        var failure = await Assert.That(() => Compose(trip, tenant: null)).Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("has no tenant");
    }

    private static List<OutboxEntry> Compose(object aggregate, TenantId? tenant)
    {
        MessageCatalog catalog = new([new ModuleDescriptor("platform", [typeof(OutboxComposerTests).Assembly])]);
        using var services = new ServiceCollection()
            .AddSingleton<ITriggerContext>(new Work())
            .AddSingleton(new PendingMessages(catalog))
            .BuildServiceProvider();
        using var context = new FaresDbContext();
        context.Attach(aggregate);

        return new OutboxComposer(catalog, TimeProvider.System).Compose(services, [context], tenant);
    }

    internal sealed class Fare(Guid id) : AggregateRoot<Guid>(id)
    {
        public void Change() => Raise(new FareChanged(Id));
    }

    internal sealed class Trip(Guid id) : AggregateRoot<Guid>(id)
    {
        public void Book() => Raise(new TripBooked(Id));

        public void Announce() => Raise(new TripAnnounced(Id));
    }

    internal sealed class FareConfiguration : IEntityTypeConfiguration<Fare>
    {
        public void Configure(EntityTypeBuilder<Fare> builder)
        {
            builder.IsGlobal(GlobalAccess.ReadWrite);
            builder.HasKey(fare => fare.Id);
        }
    }

    internal sealed class TripConfiguration : IEntityTypeConfiguration<Trip>
    {
        public void Configure(EntityTypeBuilder<Trip> builder) => builder.HasKey(trip => trip.Id);
    }

    internal sealed record FareChanged(Guid FareId) : IDomainEvent;

    internal sealed record TripBooked(Guid TripId) : IDomainEvent;

    internal sealed record TripAnnounced(Guid TripId) : IDomainEvent;

    [Event("platform.fare.changed", IsGlobal = true)]
    internal sealed record FareChangedV1(Guid FareId) : IIntegrationEvent;

    [Event("platform.trip.booked")]
    internal sealed record TripBookedV1(Guid TripId) : IIntegrationEvent;

    [Event("platform.trip.announced", IsGlobal = true)]
    internal sealed record TripAnnouncedV1(Guid TripId) : IIntegrationEvent;

    internal sealed class FareChangedPublisher : IPublisher<FareChanged, FareChangedV1>
    {
        public FareChangedV1 Map(FareChanged domainEvent) => new(domainEvent.FareId);
    }

    internal sealed class TripBookedPublisher : IPublisher<TripBooked, TripBookedV1>
    {
        public TripBookedV1 Map(TripBooked domainEvent) => new(domainEvent.TripId);
    }

    internal sealed class TripAnnouncedPublisher : IPublisher<TripAnnounced, TripAnnouncedV1>
    {
        public TripAnnouncedV1 Map(TripAnnounced domainEvent) => new(domainEvent.TripId);
    }

    private sealed class FaresDbContext()
        : ModuleDbContext(new DbContextOptionsBuilder<FaresDbContext>().UseNpgsql("Host=unused").Options, "platform");

    private sealed class Work : ITriggerContext
    {
        public static readonly Locale Spanish = Locale.Create("es").Value;

        public string? ModuleName => "platform";

        public string? MessageId => null;

        public string? CorrelationId => "0193b3a000007000800000000000000b";

        public long? ExpectedVersion => null;

        public Locale? Locale => Spanish;
    }
}
