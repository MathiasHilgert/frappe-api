using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>
/// Each run is one operation, however many times it is attempted, and knows who started the chain it belongs to.
/// </summary>
public sealed class OperationTests
{
    private static readonly ActorReference Ana = new(Actor.PersonType, "7f3a");

    [Test]
    public async Task RetriedRun_IsTheSameOperation_AndAnotherRunIsAnotherOne()
    {
        await using var harness = new PipelineHarness();
        List<Guid?> operations = [];

        for (var run = 0; run < 2; run++)
        {
            await harness.Pipeline.RunAsync(
                PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(),
                (scope, _) =>
                {
                    operations.Add(scope.Services.GetRequiredService<ITriggerContext>().OperationId);
                    return scope.Attempt == 1
                        ? throw new TransientFailureException()
                        : ValueTask.FromResult(Result.Success);
                },
                value => TriggerVerdict.Of(value),
                CancellationToken.None
            );
        }

        await Assert.That(operations.Count).IsEqualTo(4);
        await Assert.That(operations[0]).IsNotNull();
        await Assert.That(operations[1]).IsEqualTo(operations[0]);
        await Assert.That(operations[2]).IsNotEqualTo(operations[0]);
        await Assert.That(operations[3]).IsEqualTo(operations[2]);
    }

    [Test]
    public async Task Caller_StartsWhatTheyAskFor()
    {
        await using var harness = new PipelineHarness();

        var (actor, initiator) = await SeenAsync(harness, TestPrincipal.User);

        await Assert.That(actor.Reference).IsEqualTo(new ActorReference(Actor.PersonType, "user-1"));
        await Assert.That(initiator).IsEqualTo(actor.Reference);
    }

    [Test]
    public async Task Message_IsHandledByTheSystem_AndStartedByWhomItSays()
    {
        await using var harness = new PipelineHarness();

        var (actor, initiator) = await SeenAsync(harness, TestPrincipal.System, Ana);

        await Assert.That(actor.Type).IsEqualTo(Actor.SystemType);
        await Assert.That(initiator).IsEqualTo(Ana);
    }

    [Test]
    public async Task WorkNobodyAskedFor_WasStartedByNobody()
    {
        await using var harness = new PipelineHarness(defaultAuthorizer: true);

        await Assert.That((await SeenAsync(harness, TestPrincipal.System)).Initiator).IsNull();
        await Assert.That((await SeenAsync(harness, TestPrincipal.Anonymous)).Initiator).IsNull();
    }

    private static async Task<(Actor Actor, ActorReference? Initiator)> SeenAsync(
        PipelineHarness harness,
        TestPrincipal principal,
        ActorReference? initiator = null
    )
    {
        (Actor, ActorReference?)? seen = null;
        var invocation = PipelineHarness.Invocation<AssembleWidget, AssembleWidgetHandler>(principal);
        await harness.Pipeline.RunAsync(
            invocation with
            {
                Initiator = initiator,
                Descriptor = invocation.Descriptor with
                {
                    Kind = principal.Kind == PrincipalKind.System ? TriggerKind.Subscriber : TriggerKind.Endpoint,
                    Policy =
                        principal.Kind == PrincipalKind.Anonymous
                            ? new PublicAttribute()
                            : invocation.Descriptor.Policy,
                },
            },
            (scope, _) =>
            {
                seen = (
                    scope.Services.GetRequiredService<ICurrentPrincipal>().Actor,
                    scope.Services.GetRequiredService<ITriggerContext>().Initiator
                );
                return ValueTask.FromResult(Result.Success);
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );
        return seen!.Value;
    }
}
