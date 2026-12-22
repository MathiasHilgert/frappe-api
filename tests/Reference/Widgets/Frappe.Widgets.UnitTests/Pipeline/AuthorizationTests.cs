using Frappe.Platform.Triggers;
using TUnit.Assertions.Enums;

namespace Frappe.Widgets.UnitTests.Pipeline;

public sealed class AuthorizationTests
{
    [Test]
    public async Task UserWithoutThePermission_IsForbiddenAndTheHandlerNeverRuns()
    {
        await using var harness = new PipelineHarness();
        harness.Authorizer.Granted.Clear();

        var outcome = await harness.AssembleAsync();

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Forbidden);
        await Assert.That(outcome.Steps[^1]).IsEqualTo(TriggerStep.Authorization);
        await Assert
            .That(harness.UnitOfWork.Entries)
            .IsEquivalentTo(["begin", "rollback"], CollectionOrdering.Matching);
        await Assert.That(harness.Store.Committed).IsEmpty();
    }

    [Test]
    public async Task AnonymousCaller_OfAPermissionMessage_IsUnauthenticated()
    {
        await using var harness = new PipelineHarness();

        var outcome = await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(TestPrincipal.Anonymous)
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Unauthenticated);
    }

    [Test]
    public async Task MessageWithoutAPolicy_IsForbidden()
    {
        await using var harness = new PipelineHarness();

        var outcome = await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<UndeclaredMessage, AssembleWidgetHandler>()
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Forbidden);
    }

    [Test]
    public async Task FailingAuthorizer_DeniesInsteadOfAllowing()
    {
        await using var harness = new PipelineHarness();
        harness.Authorizer.Throws = true;

        var outcome = await harness.AssembleAsync();

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Forbidden);
    }

    [Test]
    public async Task DefaultAuthorizer_DeniesEveryPermission()
    {
        await using var harness = new PipelineHarness(defaultAuthorizer: true);

        var outcome = await harness.AssembleAsync();

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Forbidden);
    }

    [Test]
    public async Task SystemMessage_CalledByAUser_IsForbidden()
    {
        await using var harness = new PipelineHarness();

        var outcome = await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<PurgeWidgets, AssembleWidgetHandler>()
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Forbidden);
    }

    [Test]
    public async Task SystemPrincipal_OnAnEndpoint_IsForbidden()
    {
        await using var harness = new PipelineHarness();

        var outcome = await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(TestPrincipal.System)
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Forbidden);
    }

    [Test]
    public async Task SystemPrincipal_OnASubscriber_SatisfiesAnyPolicyWithoutAskingTheAuthorizer()
    {
        await using var harness = new PipelineHarness();
        harness.Authorizer.Throws = true;

        var outcome = await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(
                TestPrincipal.System,
                TriggerKind.Subscriber
            )
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
    }

    [Test]
    public async Task OwnMessage_OfAnybodySignedIn_Runs_WithoutAskingTheAuthorizer()
    {
        await using var harness = new PipelineHarness();
        harness.Authorizer.Throws = true;

        var outcome = await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<ReadOwnWidgets, AssembleWidgetHandler>(TestPrincipal.Person)
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Succeeded);
    }

    [Test]
    public async Task OwnMessage_OfNobody_OrOfASessionWithNoAccount_IsUnauthenticated()
    {
        await using var harness = new PipelineHarness();

        foreach (var caller in new[] { TestPrincipal.Anonymous, TestPrincipal.User })
        {
            var outcome = await harness.AssembleAsync(
                invocation: PipelineHarness.Invocation<ReadOwnWidgets, AssembleWidgetHandler>(caller)
            );

            await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Unauthenticated);
        }
    }

    [Test]
    [Arguments(null, TriggerStatus.ReauthenticationRequired)]
    [Arguments(5 * 60, TriggerStatus.ReauthenticationRequired)]
    [Arguments((5 * 60) - 1, TriggerStatus.Succeeded)]
    [Arguments(0, TriggerStatus.Succeeded)]
    [Arguments(-60, TriggerStatus.Succeeded)]
    [Arguments(-5 * 60, TriggerStatus.ReauthenticationRequired)]
    public async Task DelicateMessage_NeedsAProofOfTheLastFiveMinutes(int? secondsAgo, TriggerStatus expected)
    {
        await using var harness = new PipelineHarness();
        var caller = TestPrincipal.Person with
        {
            ProvenAt = secondsAgo is { } seconds ? harness.Time.GetUtcNow().AddSeconds(-seconds) : null,
        };

        var outcome = await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<ReplaceOwnWidgets, AssembleWidgetHandler>(caller)
        );

        await Assert.That(outcome.Status).IsEqualTo(expected);
    }

    [Test]
    public async Task DelicateMessage_OfWhoMayNotDoIt_IsForbidden_AndAsksForNoProof()
    {
        await using var harness = new PipelineHarness();
        harness.Authorizer.Granted.Clear();

        var outcome = await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<AssembleProvenWidget, AssembleWidgetHandler>()
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Forbidden);
    }

    [Test]
    public async Task UnavailableRequiredDependency_FailsBeforeTheHandler()
    {
        await using var harness = new PipelineHarness();
        harness.Health.Down.Add(typeof(IWidgetRepository));

        var outcome = await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<AssembleCheckedWidget, AssembleWidgetHandler>()
        );

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(outcome.Error!.Code).IsEqualTo(PlatformErrors.DependencyUnavailableCode);
        await Assert.That(outcome.Error.Kind).IsEqualTo(ErrorKind.Unavailable);
        await Assert.That(outcome.Steps[^1]).IsEqualTo(TriggerStep.RequiredDependencies);
        await Assert.That(harness.Store.Committed).IsEmpty();
    }
}
