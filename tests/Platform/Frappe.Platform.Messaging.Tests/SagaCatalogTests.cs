using Frappe.Platform.Triggers;

namespace Frappe.Platform.Messaging.Tests;

/// <summary>A saga that is wired wrong stops the host at startup, not the process of a customer months later.</summary>
public sealed class SagaCatalogTests
{
    [Test]
    public async Task TwoSagasOfAModule_MayStartOnTheSameEvent_EachWithItsOwnConsumer()
    {
        var subscribers = Catalog(typeof(GadgetSaga), typeof(RivalSaga)).Subscribers;

        await Assert
            .That(subscribers.Select(subscriber => subscriber.Consumer).ToArray())
            .IsEquivalentTo(["gadgets-GadgetSaga-GadgetBuiltV1", "gadgets-RivalSaga-GadgetBuiltV1"]);
        await Assert.That(subscribers.All(subscriber => subscriber.Trigger.Kind == TriggerKind.Saga)).IsTrue();
    }

    [Test]
    [Arguments(typeof(NeverStartedSaga), "started by exactly one message")]
    [Arguments(typeof(TwiceStartedSaga), "started by exactly one message")]
    [Arguments(typeof(UncorrelatedSaga), nameof(GadgetBuiltV2))]
    [Arguments(typeof(TwoKeysSaga), "same key")]
    [Arguments(typeof(CatalogueSaga), "inside a tenant")]
    public async Task SagaWiredWrong_IsRejected_AndToldWhy(Type saga, string says)
    {
        var failure = await Assert.That(() => Catalog(saga)).Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(says);
    }

    [Test]
    public async Task EventOfASaga_HandledByASubscriberInItsModule_IsRejected()
    {
        var failure = await Assert
            .That(() => Catalog(typeof(GadgetSaga), typeof(GadgetBuiltSubscriber)))
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("handled by a saga of the module 'gadgets'");
    }

    private static MessageCatalog Catalog(params Type[] types) => new([.. types.Select(type => ("gadgets", type))]);
}
