using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>What changes nothing and is told to the audit all the same: refusals, delicate reads and failed sessions.</summary>
public sealed class AuditNoticeTests
{
    private static readonly TriggerSource Here = new("203.0.113.7", "Chrome, Android");

    [Test]
    public async Task Refusal_IsTold_WithWhoAskedForWhat_AndFromWhere()
    {
        await using var harness = new PipelineHarness();
        harness.Authorizer.Granted.Clear();

        await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>() with
            {
                Source = Here,
            }
        );

        var notice = harness.Audit.Notices.Single();
        await Assert.That(notice.Kind).IsEqualTo(AuditNoticeKind.Denied);
        await Assert.That(notice.Descriptor.Message).IsEqualTo(typeof(AssembleWidget));
        await Assert.That(notice.Actor.Reference).IsEqualTo(new ActorReference(Actor.PersonType, "user-1"));
        await Assert.That(notice.TenantId).IsEqualTo(TestPrincipal.Tenant);
        await Assert.That(notice.Source).IsEqualTo(Here);
        await Assert.That(notice.OperationId).IsNotEqualTo(Guid.Empty);
    }

    [Test]
    public async Task Refusal_IsToldOnceTheWorkIsOver_AndDoesNotLeaveWithTheCaller()
    {
        await using var harness = new PipelineHarness();
        harness.Authorizer.Granted.Clear();
        using CancellationTokenSource caller = new();

        await harness.Pipeline.RunAsync(
            PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(),
            (_, _) => ValueTask.FromResult(Result.Success),
            value => TriggerVerdict.Of(value),
            caller.Token
        );

        await Assert.That(harness.Audit.LastStep.Single()).IsEqualTo("rollback");
        await Assert.That(harness.Audit.CanBeCancelled.Single()).IsFalse();
    }

    [Test]
    [Arguments(false, false)]
    [Arguments(true, false)]
    [Arguments(false, true)]
    public async Task RefusalOfWhoLeftMeanwhile_IsToldAllTheSame(bool isOfTheHandler, bool hasKey)
    {
        await using var harness = new PipelineHarness();
        using CancellationTokenSource caller = new();
        if (!isOfTheHandler)
        {
            harness.Authorizer.Granted.Clear();
            harness.Authorizer.Asked = caller.Cancel;
        }

        await harness.Pipeline.RunAsync(
            PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>() with
            {
                Idempotency = hasKey ? PipelineHarness.Key("key-1") : null,
            },
            async (_, _) =>
            {
                await caller.CancelAsync();
                return Result.Failure(Error.Forbidden("widgets.test.refused", "Refused."));
            },
            value => TriggerVerdict.Of(value),
            caller.Token
        );

        await Assert.That(harness.Audit.Notices.Single().Kind).IsEqualTo(AuditNoticeKind.Denied);
    }

    [Test]
    public async Task RefusalThatCannotBeWritten_IsStillARefusal()
    {
        await using var harness = new PipelineHarness();
        harness.Authorizer.Granted.Clear();
        harness.Audit.IsDown = true;

        var outcome = await harness.AssembleAsync();

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Forbidden);
    }

    [Test]
    public async Task AuthorizerThatBreaks_IsAnOutage_AndNobodyIsTold()
    {
        await using var harness = new PipelineHarness();
        harness.Authorizer.Throws = true;

        var outcome = await harness.AssembleAsync();

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Forbidden);
        await Assert.That(harness.Audit.Notices).IsEmpty();
    }

    [Test]
    public async Task WhoeverHasNoSession_OrHasToProveItAgain_WasNotRefused()
    {
        await using var harness = new PipelineHarness();

        var stranger = await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(TestPrincipal.Anonymous)
        );
        var unproven = await harness.AssembleAsync(
            invocation: PipelineHarness.Invocation<AssembleProvenWidget, AssembleWidgetHandler>()
        );

        await Assert.That(stranger.Status).IsEqualTo(TriggerStatus.Unauthenticated);
        await Assert.That(unproven.Status).IsEqualTo(TriggerStatus.ReauthenticationRequired);
        await Assert.That(harness.Audit.Notices).IsEmpty();
    }

    [Test]
    public async Task WorkThatChangesSomething_OrFails_OrOnlyReads_IsNotToldApart()
    {
        await using var harness = new PipelineHarness();

        await harness.AssembleAsync();
        await RunAsync<AssembleWidget>(harness, WidgetErrors.NoParts);
        await RunAsync<GetWidget>(harness, "read");

        await Assert.That(harness.Audit.Notices).IsEmpty();
    }

    [Test]
    public async Task DelicateRead_IsToldBeforeTheAnswer_WithWhatItShowed()
    {
        await using var harness = new PipelineHarness();

        var outcome = await RunAsync<ReadDelicateWidgets>(harness, "read", note =>
        {
            note.About<Widget>("91c4");
            note.About<Widget>("91c4");
        });

        var notice = harness.Audit.Notices.Single();
        await Assert.That(outcome.Value!.Value).IsEqualTo("read");
        await Assert.That(notice.Kind).IsEqualTo(AuditNoticeKind.Read);
        await Assert.That(notice.Subjects.Single()).IsEqualTo(new AuditSubject(nameof(Widget), "91c4"));
        await Assert.That(harness.Audit.LastStep.Single()).IsEqualTo("commit");
        await Assert.That(harness.Audit.CanBeCancelled.Single()).IsTrue();
    }

    [Test]
    public async Task DelicateReadThatCannotBeWritten_IsNotAnswered()
    {
        await using var harness = new PipelineHarness();
        harness.Audit.IsDown = true;

        var outcome = await RunAsync<ReadDelicateWidgets>(harness, "read");

        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(outcome.Error!.Code).IsEqualTo(PlatformErrors.DependencyUnavailableCode);
        await Assert.That(outcome.Value is null).IsTrue();
    }

    [Test]
    public async Task DelicateReadThatFoundNothing_ShowedNothing()
    {
        await using var harness = new PipelineHarness();

        await RunAsync<ReadDelicateWidgets>(harness, WidgetErrors.NotFound(WidgetId.New()));

        await Assert.That(harness.Audit.Notices).IsEmpty();
    }

    [Test]
    public async Task FailureToComeIn_IsTold_AndComingInIsNot()
    {
        await using var harness = new PipelineHarness();

        await RunAsync<EnterWorkshop>(harness, "in", principal: TestPrincipal.Anonymous);
        await RunAsync<EnterWorkshop>(
            harness,
            WidgetErrors.NoParts,
            note => note.About<Widget>("91c4"),
            TestPrincipal.Anonymous
        );

        var notice = harness.Audit.Notices.Single();
        await Assert.That(notice.Kind).IsEqualTo(AuditNoticeKind.FailedSession);
        await Assert.That(notice.Actor).IsEqualTo(Actor.Anonymous);
        await Assert.That(notice.Subjects.Single().Id).IsEqualTo("91c4");
    }

    [Test]
    public async Task ChangeThatIsAlsoATryToComeIn_IsToldWhenItFails_FromTheMomentItIsOne()
    {
        await using var harness = new PipelineHarness();

        await RunAsync<AssembleWidget>(harness, "assembled", note => note.TriesToComeIn());
        await RunAsync<AssembleWidget>(harness, WidgetErrors.NoParts);
        await RunAsync<AssembleWidget>(harness, PlatformErrors.DependencyUnavailable, note => note.TriesToComeIn());
        await Assert.That(harness.Audit.Notices).IsEmpty();

        await RunAsync<AssembleWidget>(harness, WidgetErrors.NoParts, note => note.TriesToComeIn());

        await Assert.That(harness.Audit.Notices.Single().Kind).IsEqualTo(AuditNoticeKind.FailedSession);
    }

    [Test]
    public async Task OutageOfOurs_AndARequestThatMakesNoSense_AreNoTryToComeIn()
    {
        await using var harness = new PipelineHarness();

        await RunAsync<EnterWorkshop>(harness, PlatformErrors.DependencyUnavailable);
        await RunAsync<EnterWorkshop>(harness, WidgetName.Create(string.Empty).Error);

        await Assert.That(harness.Audit.Notices).IsEmpty();
    }

    [Test]
    public async Task WhoeverProvesWhoTheyAre_IsTheActorFromThere_AndStartsWhatFollows()
    {
        await using var harness = new PipelineHarness();
        var ana = Actor.Person("7f3a", "Ana");
        (Actor Actor, ActorReference? Initiator, PrincipalKind Kind)? seen = null;

        await RunAsync<EnterWorkshop>(
            harness,
            "in",
            (note, services) =>
            {
                note.ProvedToBe(ana);
                var principal = services.GetRequiredService<ICurrentPrincipal>();
                seen = (principal.Actor, services.GetRequiredService<ITriggerContext>().Initiator, principal.Kind);
            },
            TestPrincipal.Anonymous
        );

        await Assert.That(seen!.Value.Actor).IsEqualTo(ana);
        await Assert.That(seen.Value.Initiator).IsEqualTo(ana.Reference);

        // Only the audit knows: nothing is allowed to whoever has no session yet.
        await Assert.That(seen.Value.Kind).IsEqualTo(PrincipalKind.Anonymous);
    }

    [Test]
    public async Task WhoeverHasASession_IsNobodyElse()
    {
        await using var harness = new PipelineHarness();
        Actor? seen = null;

        await RunAsync<EnterWorkshop>(harness, "in", (note, services) =>
        {
            note.ProvedToBe(Actor.Person("7f3a", "Ana"));
            seen = services.GetRequiredService<ICurrentPrincipal>().Actor;
        });

        await Assert.That(seen!.Id).IsEqualTo("user-1");
    }

    [Test]
    public async Task Source_IsNeverShown() =>
        await Assert
            .That($"{Here} {PipelineHarness.Invocation<GetWidget, GetWidgetHandler>() with { Source = Here }}")
            .DoesNotContain("203.0.113.7");

    [Test]
    public async Task Notice_NeverShowsWhatIsPersonal()
    {
        await using var harness = new PipelineHarness();

        await RunAsync<EnterWorkshop>(harness, WidgetErrors.NoParts, note => note.Because("Eva asked"));

        await Assert.That(harness.Audit.Notices.Single().Reason).IsEqualTo("Eva asked");
        await Assert.That(harness.Audit.Notices.Single().ToString()).DoesNotContain("Eva");
    }

    /// <summary>Whoever may do it and asks for a part they may not see is refused as anybody else.</summary>
    [Test]
    public async Task RefusalOfTheHandler_IsToldAsAnyOther()
    {
        await using var harness = new PipelineHarness();

        var outcome = await RunAsync<GetWidget>(
            harness,
            Error.Forbidden("widgets.widget.not_that_part", "Not that part.")
        );

        // Whoever asked still gets the answer of the handler, which says what they may not see.
        await Assert.That(outcome.Status).IsEqualTo(TriggerStatus.Failed);
        await Assert.That(harness.Audit.Notices.Single().Kind).IsEqualTo(AuditNoticeKind.Denied);
    }

    [Test]
    public async Task ReadThatFollowsAnother_IsNotToldAgain()
    {
        await using var harness = new PipelineHarness();

        await RunAsync<ReadDelicateWidgets>(harness, "first");
        await RunAsync<ReadDelicateWidgets>(harness, "second", audit => audit.FollowsARead());

        await Assert.That(harness.Audit.Notices.Single().Kind).IsEqualTo(AuditNoticeKind.Read);
    }

    private static ValueTask<TriggerOutcome<Result<string>>> RunAsync<TMessage>(
        PipelineHarness harness,
        Result<string> result,
        Action<IAuditNote> note,
        TestPrincipal? principal = null
    ) => RunAsync<TMessage>(harness, result, (audit, _) => note(audit), principal);

    private static async ValueTask<TriggerOutcome<Result<string>>> RunAsync<TMessage>(
        PipelineHarness harness,
        Result<string> result,
        Action<IAuditNote, IServiceProvider>? note = null,
        TestPrincipal? principal = null
    )
    {
        using var caller = new CancellationTokenSource();
        var invocation = PipelineHarness.Invocation<TMessage, GetWidgetHandler>(principal);
        if (typeof(TMessage) == typeof(EnterWorkshop))
            harness.Authorizer.Granted.Add(FakeAuthorizer.Everybody);

        return await harness.Pipeline.RunAsync(
            invocation,
            (scope, _) =>
            {
                note?.Invoke(scope.Services.GetRequiredService<IAuditNote>(), scope.Services);
                return ValueTask.FromResult(result);
            },
            value => TriggerVerdict.Of(value),
            caller.Token
        );
    }
}
