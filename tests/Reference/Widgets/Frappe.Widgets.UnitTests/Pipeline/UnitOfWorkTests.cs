using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Testing;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;
using ReplaceWidget = Frappe.Widgets.Application.Widgets.ReplaceWidget.ReplaceWidget;
using ReplaceWidgetHandler = Frappe.Widgets.Application.Widgets.ReplaceWidget.ReplaceWidgetHandler;

namespace Frappe.Widgets.UnitTests.Pipeline;

public sealed class UnitOfWorkTests
{
    private static readonly TriggerStep[] MessageOnlySteps =
    [
        TriggerStep.InboxDedupe,
        TriggerStep.DeadlineCheck,
        TriggerStep.IdempotencyReservation,
    ];

    [Test]
    public async Task SuccessfulCommand_RunsTheStepsInTheDeclaredOrderAndCommitsOnce()
    {
        await using var harness = new PipelineHarness();

        var outcome = await harness.AssembleAsync();

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert
            .That(outcome.Steps)
            .IsEquivalentTo(TriggerPipelineOrder.Steps.Except(MessageOnlySteps), CollectionOrdering.Matching);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "flush", "commit"], CollectionOrdering.Matching);
        await Assert.That(harness.UnitOfWork.Opened.Single()).IsEqualTo(new(TestPrincipal.Tenant, ReadOnly: false));
        await Assert.That(harness.Store.Committed.Single().Id).IsEqualTo(outcome.Value!.Value);
    }

    [Test]
    public async Task TriggerWithEveryOptionalStep_RunsExactlyTheDeclaredOrder()
    {
        await using var harness = new PipelineHarness();
        var invocation = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(
            TestPrincipal.System,
            TriggerKind.Subscriber
        );
        invocation = invocation with
        {
            Descriptor = invocation.Descriptor with { Consumer = PipelineHarness.Consumer },
            MessageId = "message-1",
            ExpiresAt = WidgetBuilder.Now.AddMinutes(5),
            Idempotency = PipelineHarness.Key("key-1"),
        };

        var outcome = await harness.AssembleAsync(invocation: invocation);

        await Assert.That(outcome.Steps).IsEquivalentTo(TriggerPipelineOrder.Steps, CollectionOrdering.Matching);
    }

    /// <summary>
    /// The version that the caller sent is of what the rest changes. It counts again after the part, however that one
    /// ends.
    /// </summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task PartThatIsWrittenFirst_IsOfNoVersionOfTheCaller(bool isGood)
    {
        await using var harness = new PipelineHarness();
        List<long?> versions = [];

        await harness.Pipeline.RunAsync(
            PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>() with
            {
                ExpectedVersion = 7,
            },
            async (scope, token) =>
            {
                var run = scope.Services.GetRequiredService<ITriggerContext>();
                versions.Add(run.ExpectedVersion);
                var first = await scope
                    .Services.GetRequiredService<IWriteFirst>()
                    .RunAsync(
                        _ =>
                        {
                            versions.Add(run.ExpectedVersion);
                            return ValueTask.FromResult(isGood ? Result.Success : WidgetErrors.NoParts);
                        },
                        token
                    );
                versions.Add(run.ExpectedVersion);
                return first.IsSuccess == isGood ? Result.Success : first;
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

        await Assert.That(versions).IsEquivalentTo(new long?[] { 7, null, 7 }, CollectionOrdering.Matching);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "part", "flush", "commit"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task CommandWithAnIdempotencyKey_ReservesItBetweenTheChecksAndTheWork()
    {
        await using var harness = new PipelineHarness();
        var invocation = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>() with
        {
            Idempotency = PipelineHarness.Key("key-1"),
        };

        var outcome = await harness.AssembleAsync(invocation: invocation);

        // No unit of work is open while the reservation uses a connection of its own.
        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "rollback", "reserve", "begin", "flush", "commit"], CollectionOrdering.Matching);
        await Assert
            .That(harness.UnitOfWork.Opened.Select(options => options.ReadOnly))
            .IsEquivalentTo([true, false], CollectionOrdering.Matching);
    }

    [Test]
    public async Task FailedCommand_RollsBackAndCommitsNothing()
    {
        await using var harness = new PipelineHarness();
        await harness.AssembleAsync("Sprocket");
        harness.UnitOfWork.Entries.Clear();

        var outcome = await harness.AssembleAsync("Sprocket");

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(outcome.Value!.Error).IsEqualTo(WidgetErrors.NameTaken);
        await Assert.That(outcome.Steps[^1]).IsEqualTo(TriggerStep.Handler);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "rollback"], CollectionOrdering.Matching);
        await Assert.That(harness.Store.Committed.Count).IsEqualTo(1);
    }

    [Test]
    public async Task HandlerCallingOtherHandlers_JoinsOneUnitOfWork()
    {
        await using var harness = new PipelineHarness();
        var replaced = (await harness.AssembleAsync("Sprocket")).Value!.Value;
        harness.UnitOfWork.Entries.Clear();

        var outcome = await harness.DispatchAsync<ReplaceWidget, Result<WidgetId>>(
            new(replaced, WidgetBuilder.Name("Cog"), [WidgetBuilder.Part()]),
            PipelineHarness.Invocation<ReplaceWidget, ReplaceWidgetHandler>()
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "flush", "commit"], CollectionOrdering.Matching);
        await Assert
            .That(harness.Store.Committed.Select(widget => widget.Name.Value))
            .IsEquivalentTo(["Sprocket", "Cog"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task HandlerWhoseSecondInnerCallFails_CommitsNeitherChange()
    {
        await using var harness = new PipelineHarness();
        var replaced = (await harness.AssembleAsync("Sprocket")).Value!.Value;
        await harness.AssembleAsync("Cog");
        harness.UnitOfWork.Entries.Clear();

        var outcome = await harness.DispatchAsync<ReplaceWidget, Result<WidgetId>>(
            new(replaced, WidgetBuilder.Name("Cog"), [WidgetBuilder.Part()]),
            PipelineHarness.Invocation<ReplaceWidget, ReplaceWidgetHandler>()
        );

        await Assert.That(outcome.Value!.Error).IsEqualTo(WidgetErrors.NameTaken);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "rollback"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Query_RunsInAReadOnlyTransaction()
    {
        await using var harness = new PipelineHarness();

        var outcome = await harness.Pipeline.RunAsync(
            PipelineHarness.Invocation<GetWidget, GetWidgetHandler>(),
            (scope, token) =>
                scope
                    .Services.GetRequiredService<IQueryHandler<GetWidget, Result<WidgetResponse>>>()
                    .Handle(new GetWidget(WidgetId.New()), token),
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(harness.UnitOfWork.Opened.Single().ReadOnly).IsTrue();
    }

    [Test]
    public async Task FlushFailure_RollsBackAndReturnsTheTypedError()
    {
        await using var harness = new PipelineHarness();
        harness.UnitOfWork.FlushError = WidgetErrors.NameTaken;

        var outcome = await harness.AssembleAsync();

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(outcome.Error).IsEqualTo(WidgetErrors.NameTaken);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "flush", "rollback"], CollectionOrdering.Matching);
        await Assert.That(harness.Store.Committed).IsEmpty();
    }

    [Test]
    public async Task CommitFailure_RollsBackAndReturnsTheTypedError()
    {
        await using var harness = new PipelineHarness();
        harness.UnitOfWork.CommitError = WidgetErrors.NameTaken;

        var outcome = await harness.AssembleAsync();

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(outcome.Error).IsEqualTo(WidgetErrors.NameTaken);
        await Assert.That(outcome.Steps[^1]).IsEqualTo(TriggerStep.Commit);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "flush", "rollback"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task WhateverAsksForAConnectionOfItsOwn_FindsNoUnitOfWorkOpen()
    {
        await using var harness = new PipelineHarness();
        var invocation = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>() with
        {
            Idempotency = PipelineHarness.Key("key-1"),
        };
        harness.UnitOfWork.CommitFailures = 1;
        await harness.AssembleAsync(invocation: invocation);
        harness.Authorizer.Granted.Clear();
        await harness.AssembleAsync();

        // The reservation, its lookup on the retry, and the refusal the audit is told.
        await Assert
            .That(harness.UnitOfWork.OpenWhenAnotherConnectionWasAsked)
            .IsEquivalentTo([0, 0, 0], CollectionOrdering.Matching);
        await Assert.That(harness.UnitOfWork.Open).IsEqualTo(0);
    }

    [Test]
    public async Task RefusedCommandWithAnIdempotencyKey_ReservesNothing()
    {
        await using var harness = new PipelineHarness();
        harness.Authorizer.Granted.Clear();

        var outcome = await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>() with
            {
                Idempotency = PipelineHarness.Key("key-1"),
            }
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Forbidden);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "rollback"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task UnexpectedException_PropagatesAndCommitsNothing()
    {
        await using var harness = new PipelineHarness();

        var run = async () =>
            await harness.Pipeline.RunAsync<Result>(
                PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(),
                (_, _) => throw new InvalidOperationException("A bug."),
                value => TriggerVerdict.Of(value),
                CancellationToken.None
            );

        await Assert.That(run).Throws<InvalidOperationException>();
        await Assert.That(harness.UnitOfWork.Entries).IsEquivalentTo(["begin"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(TriggerKind.Endpoint, true, "Cancelled", "false")]
    [Arguments(TriggerKind.Endpoint, false, "Exception", "true")]
    [Arguments(TriggerKind.Subscriber, true, "Exception", "true")]
    public async Task CallerThatLeaves_IsNoFaultOfOurs_AndAnythingElseThatIsCancelledIs(
        TriggerKind kind,
        bool leaves,
        string outcome,
        string fault
    )
    {
        await using var harness = new PipelineHarness();
        using MetricRecorder runs = new("frappe.platform.trigger.runs");
        using CancellationTokenSource caller = new();

        var run = async () =>
            await harness.Pipeline.RunAsync<Result>(
                PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(kind: kind),
                async (_, _) =>
                {
                    if (leaves)
                        await caller.CancelAsync();

                    throw new OperationCanceledException();
                },
                value => TriggerVerdict.Of(value),
                caller.Token
            );

        await Assert.That(run).Throws<OperationCanceledException>();
        await Assert.That(harness.UnitOfWork.Entries).DoesNotContain("commit");
        var measured = runs.Measurements.Single();
        await Assert.That(measured.Labels["frappe.trigger.outcome"]).IsEqualTo(outcome);
        await Assert.That(measured.Labels["frappe.trigger.fault"]).IsEqualTo(fault);
    }

    [Test]
    public async Task RetriedAttempt_GetsAFreshScopeAndLeavesNothingBehind()
    {
        await using var harness = new PipelineHarness();
        List<FakeWidgetRepository> repositories = [];
        List<int> stagedAtStart = [];

        var outcome = await harness.Pipeline.RunAsync(
            PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(),
            async (scope, token) =>
            {
                var repository = scope.Services.GetRequiredService<FakeWidgetRepository>();
                repositories.Add(repository);
                stagedAtStart.Add(repository.Staged.Count);
                var handler = scope.Services.GetRequiredService<ICommandHandler<AssembleWidget, Result<WidgetId>>>();
                var result = await handler.Handle(PipelineHarness.Command(), token);
                return scope.Attempt == 1 ? throw new TransientFailureException() : result;
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert.That(repositories.Distinct().Count()).IsEqualTo(2);
        await Assert.That(stagedAtStart).IsEquivalentTo([0, 0], CollectionOrdering.Matching);
        await Assert.That(harness.Store.Committed.Count).IsEqualTo(1);
    }

    /// <summary>It is an outage for whoever counts them, and whoever reads the log finds what was waited for.</summary>
    [Test]
    public async Task RunThatWaitsInVain_IsNotRunAgain_AndSaysToComeBack()
    {
        await using var harness = new PipelineHarness();
        var runs = 0;

        var outcome = await harness.Pipeline.RunAsync<Result>(
            PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(),
            (_, _) =>
            {
                runs++;
                throw new WaitedTooLongException(new TimeoutException("while locking tuple in widgets"));
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

        await Assert.That(runs).IsEqualTo(1);
        await Assert
            .That((outcome.Status, outcome.Error))
            .IsEqualTo((TriggerStatus.Failed, PlatformErrors.WaitedTooLong));
        await Assert.That(harness.UnitOfWork.Entries).DoesNotContain("commit");
    }

    [Test]
    public async Task TransientCommitFailure_RerunsTheWholeTrigger()
    {
        await using var harness = new PipelineHarness();
        harness.UnitOfWork.CommitFailures = 1;

        var outcome = await harness.AssembleAsync();

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "flush", "begin", "flush", "commit"], CollectionOrdering.Matching);
        await Assert.That(harness.Store.Committed.Count).IsEqualTo(1);
    }

    [Test]
    public async Task AfterCommitAction_RunsOnlyWhenTheUnitOfWorkCommits()
    {
        await using var harness = new PipelineHarness();
        List<string> counted = [];

        async ValueTask<TriggerOutcome<Result>> RunAsync(Result result) =>
            await harness.Pipeline.RunAsync(
                PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(),
                (scope, _) =>
                {
                    var entries = harness.UnitOfWork.Entries;
                    scope.Services.GetRequiredService<IAfterCommit>().Run(() => counted.Add(entries[^1]));
                    return ValueTask.FromResult(result);
                },
                value => TriggerVerdict.Of(value),
                CancellationToken.None
            );

        await RunAsync(Result.Failure(WidgetErrors.NoParts));
        await Assert.That(counted).IsEmpty();

        await RunAsync(Result.Success);
        await Assert.That(counted).IsEquivalentTo(["commit"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ActionAskedForOnceTheRunIsOver_WaitsForNoCommit()
    {
        await using var harness = new PipelineHarness();
        IAfterCommit? afterCommit = null;
        var hasRun = false;

        await harness.Pipeline.RunAsync(
            PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(),
            (scope, _) =>
            {
                afterCommit = scope.Services.GetRequiredService<IAfterCommit>();
                return ValueTask.FromResult(Result.Success);
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );
        afterCommit!.Run(() => hasRun = true);

        await Assert.That(hasRun).IsTrue();
    }

    [Test]
    public async Task UnitOfWorkState_IsActiveInAnOrdinaryHandler_AndNoLongerOnceTheRunIsOver()
    {
        await using var harness = new PipelineHarness();
        IUnitOfWorkState? state = null;
        var isActiveInside = false;

        await harness.Pipeline.RunAsync(
            PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(),
            (scope, _) =>
            {
                state = scope.Services.GetRequiredService<IUnitOfWorkState>();
                isActiveInside = state.IsActive;
                return ValueTask.FromResult(Result.Success);
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );

        await Assert.That(isActiveInside).IsTrue();
        await Assert.That(state!.IsActive).IsFalse();
    }
}
