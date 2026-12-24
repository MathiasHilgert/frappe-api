using Frappe.Platform.Application.Abstractions.Authorization;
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
    public async Task GlobalEvent_OfAPrivateAggregate_CarriesNoTenant_EvenWhenABusinessCausedIt()
    {
        var driver = new Driver(Guid.CreateVersion7());
        driver.Move();

        var entry = Compose(driver, Tenant).Single();

        await Assert.That(entry.Envelope.TenantId).IsNull();
        await Assert.That(entry.Envelope.Locale).IsNull();
        await Assert.That(entry.Envelope.AggregateId).IsEqualTo(driver.Id.ToString("D"));
    }

    [Test]
    [Arguments(typeof(Fare), true)]
    [Arguments(typeof(Driver), true)]
    [Arguments(typeof(Trip), false)]
    public async Task GlobalModulePrivateMessage_IsOfAnyAggregateButATenants(Type aggregate, bool isAllowed)
    {
        MessageDescriptor message = new(typeof(FareChangedV1), MessageKind.Internal, "platform", "greeting")
        {
            IsGlobal = true,
        };
        using var context = new FaresDbContext();
        var entry = context.Entry(Activator.CreateInstance(aggregate, Guid.CreateVersion7())!);

        Exception? refusal = null;
        try
        {
            OutboxComposer.RefuseAGlobalMessageOfATenant(message, entry);
        }
        catch (InvalidOperationException exception)
        {
            refusal = exception;
        }

        await Assert.That(refusal is null).IsEqualTo(isAllowed);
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
    public async Task EveryEvent_SaysWhoStartedTheWork_AlsoAGlobalOne()
    {
        var trip = new Trip(Guid.CreateVersion7());
        trip.Book();
        var driver = new Driver(Guid.CreateVersion7());
        driver.Move();

        await Assert.That(Compose(trip, Tenant).Single().Envelope.Initiator).IsEqualTo(Work.Ana);
        await Assert.That(Compose(driver, tenant: null).Single().Envelope.Initiator).IsEqualTo(Work.Ana);
    }

    [Test]
    public async Task EventOfATenant_ProducedWithNoTenant_IsRefused()
    {
        var trip = new Trip(Guid.CreateVersion7());
        trip.Book();

        var failure = await Assert.That(() => Compose(trip, tenant: null)).Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("has no tenant");
    }

    [Test]
    public async Task DeletedAggregate_PublishesWhatItRaised_AtTheVersionAfterTheLastStored()
    {
        var trip = new Trip(Guid.CreateVersion7());
        MessageCatalog catalog = new([new ModuleDescriptor("platform", [typeof(OutboxComposerTests).Assembly])]);
        using var services = Services(catalog);
        using var context = new FaresDbContext();
        context.Attach(trip);
        trip.Book();
        context.Remove(trip);

        var deleted = OutboxComposer.Deleted([context]);
        // What saving does to a deleted aggregate: the change tracker forgets it.
        context.Entry(trip).State = EntityState.Detached;
        // A second module in the same unit of work: the event still leaves once, from the schema of its aggregate.
        using var other = new FaresDbContext("other");
        var entry = new OutboxComposer(catalog, TimeProvider.System)
            .Compose(services, [other, context], deleted, Tenant)
            .Single();

        await Assert.That(entry.Schema).IsEqualTo("platform");

        await Assert.That(entry.Envelope.Type).IsEqualTo("frappe.platform.trip.booked.v1");
        await Assert.That(entry.Envelope.AggregateId).IsEqualTo(trip.Id.ToString("D"));
        await Assert.That(entry.Envelope.AggregateVersion).IsEqualTo(trip.Version + 1);
    }

    [Test]
    public async Task AggregateWithNoEvent_NotDeleted_OrNeverSaved_IsNotTakenBeforeTheSave()
    {
        var silent = new Trip(Guid.CreateVersion7());
        var kept = new Trip(Guid.CreateVersion7());
        var neverSaved = new Trip(Guid.CreateVersion7());
        using var context = new FaresDbContext();
        context.Attach(silent);
        context.Attach(kept);
        kept.Book();
        context.Remove(silent);

        // Added and removed in one unit of work: it never existed, so it announces nothing.
        context.Add(neverSaved);
        neverSaved.Book();
        context.Remove(neverSaved);

        await Assert.That(OutboxComposer.Deleted([context])).IsEmpty();
    }

    private static ServiceProvider Services(MessageCatalog catalog) =>
        new ServiceCollection()
            .AddSingleton<ITriggerContext>(new Work())
            .AddSingleton(new PendingMessages(catalog))
            .BuildServiceProvider();

    private static List<OutboxEntry> Compose(object aggregate, TenantId? tenant)
    {
        MessageCatalog catalog = new([new ModuleDescriptor("platform", [typeof(OutboxComposerTests).Assembly])]);
        using var services = Services(catalog);
        using var context = new FaresDbContext();
        context.Attach(aggregate);

        return new OutboxComposer(catalog, TimeProvider.System).Compose(services, [context], [], tenant);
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

    internal sealed class Driver(Guid id) : AggregateRoot<Guid>(id)
    {
        public void Move() => Raise(new DriverMoved(Id));
    }

    internal sealed class DriverConfiguration : IEntityTypeConfiguration<Driver>
    {
        public void Configure(EntityTypeBuilder<Driver> builder)
        {
            builder.IsGlobal(GlobalAccess.Private);
            builder.HasKey(driver => driver.Id);
        }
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

    internal sealed record DriverMoved(Guid DriverId) : IDomainEvent;

    internal sealed record TripBooked(Guid TripId) : IDomainEvent;

    internal sealed record TripAnnounced(Guid TripId) : IDomainEvent;

    [Event("platform.fare.changed", IsGlobal = true)]
    internal sealed record FareChangedV1(Guid FareId) : IIntegrationEvent;

    [Event("platform.driver.moved", IsGlobal = true)]
    internal sealed record DriverMovedV1(Guid DriverId) : IIntegrationEvent;

    [Event("platform.trip.booked")]
    internal sealed record TripBookedV1(Guid TripId) : IIntegrationEvent;

    [Event("platform.trip.announced", IsGlobal = true)]
    internal sealed record TripAnnouncedV1(Guid TripId) : IIntegrationEvent;

    internal sealed class FareChangedPublisher : IPublisher<FareChanged, FareChangedV1>
    {
        public FareChangedV1 Map(FareChanged domainEvent) => new(domainEvent.FareId);
    }

    internal sealed class DriverMovedPublisher : IPublisher<DriverMoved, DriverMovedV1>
    {
        public DriverMovedV1 Map(DriverMoved domainEvent) => new(domainEvent.DriverId);
    }

    internal sealed class TripBookedPublisher : IPublisher<TripBooked, TripBookedV1>
    {
        public TripBookedV1 Map(TripBooked domainEvent) => new(domainEvent.TripId);
    }

    internal sealed class TripAnnouncedPublisher : IPublisher<TripAnnounced, TripAnnouncedV1>
    {
        public TripAnnouncedV1 Map(TripAnnounced domainEvent) => new(domainEvent.TripId);
    }

    private sealed class FaresDbContext(string schema = "platform")
        : ModuleDbContext(new DbContextOptionsBuilder<FaresDbContext>().UseNpgsql("Host=unused").Options, schema);

    private sealed class Work : ITriggerContext
    {
        public static readonly Locale Spanish = Locale.Create("es").Value;

        public static readonly ActorReference Ana = new(Actor.PersonType, "7f3a");

        public string? ModuleName => "platform";

        public Type? Message => null;

        public string? Reason => null;

        public TriggerSource? Source => null;

        public IReadOnlyList<AuditSubject> Subjects => [];

        public string? MessageId => null;

        public string? CorrelationId => "0193b3a000007000800000000000000b";

        public long? ExpectedVersion => null;

        public Locale? Locale => Spanish;

        public Guid? OperationId => null;

        public ActorReference? Initiator => Ana;
    }
}
