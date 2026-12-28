using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Messaging.Tests;

public sealed class MessageCatalogTests
{
    [Test]
    public async Task Subscriber_IsDescribedByWhatItInjectsAndDeclares()
    {
        var catalog = Catalog(("probes", typeof(CalibrateProbeSubscriber)), ("probes", typeof(CalibrateProbeHandler)));

        var subscriber = catalog.Subscribers.Single();

        await Assert.That(subscriber.Consumer).IsEqualTo("probes-CalibrateProbeSubscriber");
        await Assert.That(subscriber.Trigger.Kind).IsEqualTo(TriggerKind.Subscriber);
        await Assert.That(subscriber.Trigger.Module).IsEqualTo("probes");
        await Assert.That(subscriber.Trigger.Consumer).IsEqualTo(subscriber.Consumer);
        await Assert.That(subscriber.Trigger.Message).IsEqualTo(typeof(CalibrateProbe));
        await Assert.That(subscriber.Trigger.Policy).IsTypeOf<PermissionAttribute>();
        await Assert.That(subscriber.Trigger.AlreadyHandledCodes).Contains(SampleErrors.AlreadyCalibratedCode);
        await Assert.That(subscriber.RetryCodes).Contains(SampleErrors.NotFoundCode);
        await Assert.That(subscriber.LatestStateOnly).IsFalse();
    }

    [Test]
    public async Task SubscriberThatDispatchesNoCommand_RunsUnderTheSystemPolicy()
    {
        var catalog = Catalog(("gauges", typeof(GadgetBuiltSubscriber)));

        var subscriber = catalog.Subscribers.Single();

        await Assert.That(subscriber.Trigger.Policy).IsTypeOf<SystemAttribute>();
        await Assert.That(subscriber.LatestStateOnly).IsTrue();
        await Assert.That(subscriber.Message.Module).IsEqualTo("gadgets");
    }

    [Test]
    public async Task Subscriber_SaysHowManyItHandlesAtOnce()
    {
        var heavy = Catalog(("gauges", typeof(HeavySubscriber))).Subscribers.Single();
        var light = Catalog(("gauges", typeof(GadgetBuiltSubscriber))).Subscribers.Single();

        await Assert.That(heavy.AtOnce).IsEqualTo(4);
        await Assert.That(light.AtOnce).IsNull();
    }

    /// <summary>It would handle nothing, and nobody would know.</summary>
    [Test]
    public async Task SubscriberThatHandlesNoneAtOnce_IsRejected()
    {
        var failure = await Assert
            .That(() => Catalog(("gauges", typeof(StoppedSubscriber))))
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(nameof(StoppedSubscriber));
    }

    [Test]
    public async Task DomainEvent_FindsItsPublishers_AndOnlyThose()
    {
        var catalog = Catalog(("gadgets", typeof(GadgetBuiltPublisher)));

        var mapped = catalog
            .PublishersOf(typeof(GadgetBuilt))
            .Single()
            .Map(EmptyServices.Instance, new GadgetBuilt(Guid.Empty));

        await Assert.That(mapped).IsEqualTo(new GadgetBuiltV1(Guid.Empty));
        await Assert.That(catalog.PublishersOf(typeof(string))).IsEmpty();
    }

    [Test]
    public async Task PrivateMessageWithNoPublisher_IsGlobal_WhenItSaysSo()
    {
        MessageDescriptor greeting = new(typeof(GreetVisitor), MessageKind.Internal, "gadgets", "frappe.gadgets.greet")
        {
            IsGlobal = true,
        };
        var consumer = new SubscriberDescriptor
        {
            Subscriber = typeof(GreetVisitorSubscriber),
            Message = greeting,
            Module = "gadgets",
            Consumer = "gadgets-Greet",
            Trigger = TriggerDescriptor.Dispatching(TriggerKind.Subscriber, typeof(GreetVisitorSubscriber), []),
            RetryCodes = new HashSet<string>(StringComparer.Ordinal),
            LatestStateOnly = false,
        };

        MessageCatalog catalog = new(Array.Empty<(string Name, Type Type)>(), [new OneSubscriber(consumer)]);

        await Assert.That(catalog.IsGlobal("frappe.gadgets.greet")).IsTrue();
    }

    [Test]
    public async Task Subject_IsGlobal_OnlyWhenAGlobalEventIsPublishedOnIt()
    {
        var catalog = Catalog(
            ("gadgets", typeof(GadgetBuiltPublisher)),
            ("gadgets", typeof(GadgetCatalogueChangedPublisher))
        );

        await Assert.That(catalog.IsGlobal("frappe.gadgets.catalogue.changed.v1")).IsTrue();
        await Assert.That(catalog.IsGlobal("frappe.gadgets.gadget.built.v1")).IsFalse();
        await Assert.That(catalog.IsGlobal("frappe.unknown.thing.done.v1")).IsFalse();
    }

    [Test]
    public async Task CommandWithTwoConsumers_IsRejected()
    {
        var act = () =>
            Catalog(("probes", typeof(CalibrateProbeSubscriber)), ("probes", typeof(SecondCalibrationSubscriber)));

        await Assert.That(act).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task CommandConsumedByAnotherModule_IsRejected()
    {
        var act = () => Catalog(("gadgets", typeof(SecondCalibrationSubscriber)));

        await Assert.That(act).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task PublisherThatMapsToACommand_IsRejected()
    {
        var act = () => Catalog(("gadgets", typeof(CommandPublisher)));

        await Assert.That(act).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task PublisherOfAnotherModulesEvent_IsRejected()
    {
        var act = () => Catalog(("gauges", typeof(GadgetBuiltPublisher)));

        await Assert.That(act).Throws<InvalidOperationException>();
    }

    private static MessageCatalog Catalog(params (string Name, Type Type)[] types) => new(types);

    [AtOnce(4)]
    private sealed class HeavySubscriber : ISubscriber<GadgetBuiltV1>
    {
        public ValueTask<Result> Handle(IncomingMessage<GadgetBuiltV1> incoming, CancellationToken cancellationToken) =>
            ValueTask.FromResult(Result.Success);
    }

    [AtOnce(0)]
    private sealed class StoppedSubscriber : ISubscriber<GadgetBuiltV1>
    {
        public ValueTask<Result> Handle(IncomingMessage<GadgetBuiltV1> incoming, CancellationToken cancellationToken) =>
            ValueTask.FromResult(Result.Success);
    }

    private sealed class OneSubscriber(SubscriberDescriptor subscriber) : ISubscriberSource
    {
        public IEnumerable<SubscriberDescriptor> Subscribers => [subscriber];
    }
}
