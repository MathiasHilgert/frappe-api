using Frappe.Platform.Messaging.Nats;
using Frappe.Platform.Messaging.Nats.Internal;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Messaging.Tests;

/// <summary>How a delivery is settled: only the platform decides what is retried.</summary>
public sealed class DispositionTests
{
    private static readonly SubscriberDescriptor Subscriber = new MessageCatalog([
        ("probes", typeof(CalibrateProbeSubscriber)),
        ("probes", typeof(CalibrateProbeHandler)),
    ]).Subscribers.Single();

    [Test]
    [Arguments(TriggerStatus.Succeeded)]
    [Arguments(TriggerStatus.AlreadyHandled)]
    [Arguments(TriggerStatus.Duplicate)]
    public async Task HandledMessage_IsAcknowledged(TriggerStatus status)
    {
        var disposition = MessageProcessor.Read(Subscriber, Outcome(status));

        await Assert.That(disposition).IsEqualTo(Disposition.Ack);
    }

    [Test]
    public async Task DomainError_IsPermanent()
    {
        var failed = Outcome(
            TriggerStatus.Failed,
            Result.Failure(Error.BusinessRule(SampleErrors.DeclinedCode, "Declined."))
        );

        var disposition = MessageProcessor.Read(Subscriber, failed);

        await Assert.That(disposition).IsEqualTo(Disposition.Terminate(SampleErrors.DeclinedCode));
    }

    [Test]
    public async Task DomainErrorKind_NeverDecidesARetry()
    {
        // An "unavailable" domain error looks transient over HTTP; for a message it is still a domain error.
        var failed = Outcome(
            TriggerStatus.Failed,
            Result.Failure(Error.Unavailable(SampleErrors.DeclinedCode, "Later."))
        );

        var disposition = MessageProcessor.Read(Subscriber, failed);

        await Assert.That(disposition.Kind).IsEqualTo(DispositionKind.Terminate);
    }

    [Test]
    public async Task CodeDeclaredWithRetryOn_IsRetried()
    {
        var failed = Outcome(
            TriggerStatus.Failed,
            Result.Failure(Error.NotFound(SampleErrors.NotFoundCode, "Not yet."))
        );

        var disposition = MessageProcessor.Read(Subscriber, failed);

        await Assert.That(disposition).IsEqualTo(Disposition.Retry(SampleErrors.NotFoundCode));
    }

    [Test]
    public async Task PlatformError_IsTransient()
    {
        var conflict = Error.Conflict("platform.persistence.concurrency_conflict", "Changed by someone else.");
        var failed = new TriggerOutcome<Result>(TriggerStatus.Failed, Result.Success, conflict, []);

        var disposition = MessageProcessor.Read(Subscriber, failed);

        await Assert.That(disposition).IsEqualTo(Disposition.Retry(conflict.Code));
    }

    [Test]
    [Arguments(TriggerStatus.Forbidden)]
    [Arguments(TriggerStatus.Unauthenticated)]
    public async Task DeniedMessage_IsTerminated(TriggerStatus status)
    {
        var disposition = MessageProcessor.Read(Subscriber, Outcome(status));

        await Assert.That(disposition).IsEqualTo(Disposition.Terminate(MessagingErrorCodes.Denied));
    }

    [Test]
    [Arguments("platform.dependency.unavailable", true)]
    [Arguments(MessagingErrorCodes.UnexpectedException, true)]
    [Arguments(MessagingErrorCodes.MalformedPayload, false)]
    [Arguments(MessagingErrorCodes.MalformedEnvelope, false)]
    [Arguments(MessagingErrorCodes.Denied, false)]
    [Arguments("probes.probe.declined", false)]
    public async Task OnlyPlatformErrors_AreTransient(string code, bool expected)
    {
        await Assert.That(MessagingErrorCodes.IsTransient(code)).IsEqualTo(expected);
    }

    private static TriggerOutcome<Result> Outcome(TriggerStatus status, Result? value = null) =>
        new(status, value ?? Result.Success, Error: null, []);
}
