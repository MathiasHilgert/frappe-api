using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;

namespace Frappe.Widgets.UnitTests.Pipeline;

public sealed class MessageTriggerTests
{
    private static readonly InboxKey Key = new("widgets", PipelineHarness.Consumer, "message-1");

    [Test]
    public async Task ProcessedMessage_RecordsTheInboxRowInTheSameCommit()
    {
        await using var harness = new PipelineHarness();

        var outcome = await harness.AssembleAsync(invocation: Message());

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "flush", "inbox", "commit"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task MessageWhoseCommitIsRetried_IsProcessedOnceAndNotTakenForADuplicate()
    {
        await using var harness = new PipelineHarness();
        harness.UnitOfWork.CommitFailures = 1;

        var outcome = await harness.AssembleAsync(invocation: Message());

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(harness.Store.Committed.Count).IsEqualTo(1);
        await Assert.That(harness.Inbox.Processed).Contains(Key);
    }

    [Test]
    public async Task IdempotentRunWhoseCommitLandedAfterAll_IsNotRunAgainOnTheRetry()
    {
        await using var harness = new PipelineHarness();
        harness.UnitOfWork.CommitFailures = 1;
        var landed = new IdempotentResponse(201, new Dictionary<string, string>(StringComparer.Ordinal), default);
        harness.Idempotency.Landed = landed;
        var invocation = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>() with
        {
            Idempotency = PipelineHarness.Key("key-1"),
        };

        var outcome = await harness.AssembleAsync(invocation: invocation);

        // The first attempt's commit failed with an unknown outcome; the store says it landed.
        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Duplicate);
        await Assert.That(outcome.Idempotency!.Value.State).IsEqualTo(IdempotencyState.Completed);
        await Assert.That(outcome.Idempotency!.Value.Response).IsSameReferenceAs(landed);
    }

    [Test]
    public async Task IdempotentRunWhoseCommitIsRetried_KeepsItsReservationAndSucceeds()
    {
        await using var harness = new PipelineHarness();
        harness.UnitOfWork.CommitFailures = 1;
        var invocation = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>() with
        {
            Idempotency = PipelineHarness.Key("key-1"),
        };

        var outcome = await harness.AssembleAsync(invocation: invocation);

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(harness.Store.Committed.Count).IsEqualTo(1);
    }

    [Test]
    public async Task RedeliveredMessage_IsSkippedWithoutRunningTheHandler()
    {
        await using var harness = new PipelineHarness();
        await harness.AssembleAsync(invocation: Message());

        var outcome = await harness.AssembleAsync(invocation: Message());

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Duplicate);
        await Assert.That(outcome.Steps[^1]).IsEqualTo(TriggerStep.InboxDedupe);
        await Assert.That(harness.Store.Committed.Count).IsEqualTo(1);
    }

    [Test]
    public async Task SameMessage_ForAnotherConsumer_IsNotADuplicate()
    {
        await using var harness = new PipelineHarness();
        harness.Inbox.Processed.Add(new InboxKey("widgets", "widgets.another_consumer", Key.MessageId));

        var outcome = await harness.AssembleAsync(invocation: Message());

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
    }

    [Test]
    public async Task MessageRecordedFirstByAConcurrentDelivery_IsRolledBackAsADuplicate()
    {
        await using var harness = new PipelineHarness();
        harness.Inbox.ConcurrentDeliveryWins = true;

        var outcome = await harness.AssembleAsync(invocation: Message());

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Duplicate);
        await Assert.That(harness.Store.Committed.Count).IsEqualTo(0);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "flush", "inbox", "rollback"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ConstraintErrorDeclaredAsAlreadyHandled_CountsAsHandledEvenWhenItSurfacesAtFlush()
    {
        await using var harness = new PipelineHarness();
        harness.UnitOfWork.FlushError = WidgetErrors.NameTaken;
        var invocation = Message();
        invocation = invocation with
        {
            Descriptor = invocation.Descriptor with
            {
                AlreadyHandledCodes = new HashSet<string>(StringComparer.Ordinal) { WidgetErrors.NameTakenCode },
            },
        };

        var outcome = await harness.AssembleAsync(invocation: invocation);

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.AlreadyHandled);
        await Assert.That(harness.Inbox.Processed).Contains(Key);
        await Assert.That(harness.Store.Committed.Count).IsEqualTo(0);
    }

    [Test]
    public async Task ConstraintErrorNotDeclared_FailsWithItsError()
    {
        await using var harness = new PipelineHarness();
        harness.UnitOfWork.FlushError = WidgetErrors.NameTaken;

        var outcome = await harness.AssembleAsync(invocation: Message());

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(outcome.Error).IsEqualTo(WidgetErrors.NameTaken);
        await Assert.That(harness.Inbox.Processed).IsEmpty();
    }

    [Test]
    public async Task FailedMessage_LeavesNoInboxRow()
    {
        await using var harness = new PipelineHarness();
        await harness.AssembleAsync();

        var outcome = await harness.AssembleAsync(invocation: Message());

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(harness.Inbox.Processed).IsEmpty();
    }

    [Test]
    public async Task FailureDeclaredAsAlreadyHandled_RollsBackButRecordsTheInboxRowSeparately()
    {
        await using var harness = new PipelineHarness();
        await harness.AssembleAsync();
        harness.UnitOfWork.Entries.Clear();
        var invocation = Message();
        invocation = invocation with
        {
            Descriptor = invocation.Descriptor with
            {
                AlreadyHandledCodes = new HashSet<string>(StringComparer.Ordinal) { WidgetErrors.NameTakenCode },
            },
        };

        var outcome = await harness.AssembleAsync(invocation: invocation);

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.AlreadyHandled);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "rollback", "inbox-separately"], CollectionOrdering.Matching);
        await Assert.That(harness.UnitOfWork.OpenWhenAnotherConnectionWasAsked.Single()).IsEqualTo(0);
        await Assert.That(harness.Inbox.Processed).Contains(Key);
        await Assert.That(harness.Store.Committed.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments(-1, false)]
    [Arguments(0, true)]
    [Arguments(1, true)]
    public async Task Deadline_IsReportedToTheHandlerWhichStillRuns(int secondsPastDeadline, bool expected)
    {
        await using var harness = new PipelineHarness();
        var invocation = Message() with { ExpiresAt = WidgetBuilder.Now.AddSeconds(-secondsPastDeadline) };
        bool? isExpired = null;

        await harness.Pipeline.RunAsync(
            invocation,
            (scope, _) =>
            {
                isExpired = scope.IsExpired;
                return ValueTask.FromResult(Result.Success);
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

        await Assert.That(isExpired).IsEqualTo(expected);
    }

    [Test]
    public async Task RepeatedIdempotencyKey_DoesNotRunTheHandlerAgain()
    {
        await using var harness = new PipelineHarness();
        var invocation = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>() with
        {
            Idempotency = PipelineHarness.Key("key-1"),
        };
        await harness.AssembleAsync("Sprocket", invocation);

        var outcome = await harness.AssembleAsync("Cog", invocation);

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Duplicate);
        await Assert.That(harness.Store.Committed.Count).IsEqualTo(1);
    }

    [Test]
    public async Task ExternalEffectHandler_RunsWithNoAmbientUnitOfWorkAndEachInnerCommandCommitsItsOwn()
    {
        await using var harness = new PipelineHarness();
        var invocation = Message();
        invocation = invocation with
        {
            Descriptor = invocation.Descriptor with { KeyRetention = TimeSpan.FromHours(24) },
        };
        List<string> entriesBeforeHandler = [];

        var outcome = await harness.Pipeline.RunAsync(
            invocation,
            async (scope, token) =>
            {
                entriesBeforeHandler.AddRange(harness.UnitOfWork.Entries);
                var unitOfWork = scope.Services.GetRequiredService<IUnitOfWorkScope>();
                var handler = scope.Services.GetRequiredService<ICommandHandler<AssembleWidget, Result<WidgetId>>>();
                var started = await unitOfWork.RunAsync(
                    inner => handler.Handle(PipelineHarness.Command("Sprocket"), inner),
                    writesInbox: false,
                    token
                );
                var committedAfterStart = harness.Store.Committed.Count;
                var finished = await unitOfWork.RunAsync(
                    inner => handler.Handle(PipelineHarness.Command("Cog"), inner),
                    writesInbox: true,
                    token
                );
                return started.IsSuccess && committedAfterStart == 1 ? finished : started;
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(harness.UnitOfWork.Opened[0].ReadOnly).IsTrue();
        await Assert.That(entriesBeforeHandler).IsEquivalentTo(["begin", "commit"], CollectionOrdering.Matching);
        await Assert
            .That(harness.UnitOfWork.Entries.Skip(2))
            .IsEquivalentTo(
                ["begin", "flush", "commit", "begin", "flush", "inbox", "commit"],
                CollectionOrdering.Matching
            );
        await Assert.That(harness.Inbox.Processed).Contains(Key);
    }

    [Test]
    public async Task UnitOfWorkState_OfAnExternalEffect_IsActiveOnlyInsideEachUnitOfWorkItOpens()
    {
        await using var harness = new PipelineHarness();
        List<bool> seen = [];

        await harness.Pipeline.RunAsync(
            ExternalEffect(),
            async (scope, token) =>
            {
                var state = scope.Services.GetRequiredService<IUnitOfWorkState>();
                seen.Add(state.IsActive);
                var result = await scope
                    .Services.GetRequiredService<IUnitOfWorkScope>()
                    .RunAsync(
                        _ =>
                        {
                            seen.Add(state.IsActive);
                            return ValueTask.FromResult(Result.Success);
                        },
                        writesInbox: false,
                        token
                    );
                seen.Add(state.IsActive);
                return result;
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

        await Assert.That(seen).IsEquivalentTo([false, true, false], CollectionOrdering.Matching);
    }

    [Test]
    public async Task UnitOfWorkScope_InsideAnOrdinaryHandler_IsRejected()
    {
        await using var harness = new PipelineHarness();

        var run = async () =>
            await harness.Pipeline.RunAsync(
                PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(),
                (scope, token) =>
                    scope
                        .Services.GetRequiredService<IUnitOfWorkScope>()
                        .RunAsync(_ => ValueTask.FromResult(Result.Success), writesInbox: false, token),
                value => TriggerVerdict.Of(value),
                CancellationToken.None
            );

        await Assert.That(run).Throws<InvalidOperationException>();
    }

    [Test]
    [Arguments(24 * 60, true)]
    [Arguments((24 * 60) + 1, false)]
    public async Task MessageOlderThanTheMemoryOfTheProvider_IsRefusedBeforeTheHandler(int minutesOld, bool runs)
    {
        await using var harness = new PipelineHarness();
        var hasRun = false;

        var outcome = await harness.Pipeline.RunAsync(
            ExternalEffect() with
            {
                SentAt = WidgetBuilder.Now.AddMinutes(-minutesOld),
            },
            (_, _) =>
            {
                hasRun = true;
                return ValueTask.FromResult(Result.Success);
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

        await Assert.That(hasRun).IsEqualTo(runs);
        await Assert.That(outcome.Status).IsEqualTo(runs ? TriggerStatus.Succeeded : TriggerStatus.Failed);
        await Assert.That(outcome.Error).IsEqualTo(runs ? null : PlatformErrors.KeyRetentionExceeded);
    }

    [Test]
    public async Task OldMessageAlreadyProcessed_IsStillADuplicate()
    {
        await using var harness = new PipelineHarness();
        harness.Inbox.Processed.Add(Key);

        var outcome = await harness.AssembleAsync(
            invocation: ExternalEffect() with
            {
                SentAt = WidgetBuilder.Now.AddDays(-9),
            }
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Duplicate);
    }

    [Test]
    public async Task ExternalEffectThatFails_IsNotRolledBack_AndLeavesNoInboxRow()
    {
        await using var harness = new PipelineHarness();
        await harness.AssembleAsync();
        harness.UnitOfWork.Entries.Clear();

        var outcome = await harness.AssembleAsync(invocation: ExternalEffect());

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(outcome.Steps[^1]).IsEqualTo(TriggerStep.Handler);
        await Assert.That(harness.UnitOfWork.Entries).IsEquivalentTo(["begin", "commit"], CollectionOrdering.Matching);
        await Assert.That(harness.Inbox.Processed).IsEmpty();
    }

    [Test]
    public async Task ExternalEffectWhoseChecksCannotCommit_DoesNotRunTheHandler()
    {
        await using var harness = new PipelineHarness();
        harness.UnitOfWork.CommitError = PlatformErrors.DependencyUnavailable;

        var outcome = await harness.AssembleAsync(invocation: ExternalEffect());

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(outcome.Error).IsEqualTo(PlatformErrors.DependencyUnavailable);
        await Assert.That(outcome.Steps).DoesNotContain(TriggerStep.Handler);
    }

    [Test]
    public async Task ExternalEffectWithAnIdempotencyKey_ReservesItBeforeTheUnitOfWorkOfTheHandler()
    {
        await using var harness = new PipelineHarness();

        await harness.Pipeline.RunAsync(
            ExternalEffect() with
            {
                Idempotency = PipelineHarness.Key("key-1"),
            },
            (_, _) => ValueTask.FromResult(Result.Success),
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "rollback", "reserve", "begin", "commit"], CollectionOrdering.Matching);
        await Assert
            .That(harness.UnitOfWork.Opened.Select(options => options.ReadOnly))
            .IsEquivalentTo([true, true], CollectionOrdering.Matching);
    }

    private static TriggerInvocation ExternalEffect()
    {
        var invocation = Message();
        return invocation with { Descriptor = invocation.Descriptor with { KeyRetention = TimeSpan.FromHours(24) } };
    }

    private static TriggerInvocation Message()
    {
        var invocation = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(
            TestPrincipal.System,
            TriggerKind.Subscriber
        );
        return invocation with
        {
            Descriptor = invocation.Descriptor with { Consumer = Key.Consumer },
            MessageId = Key.MessageId,
        };
    }
}
