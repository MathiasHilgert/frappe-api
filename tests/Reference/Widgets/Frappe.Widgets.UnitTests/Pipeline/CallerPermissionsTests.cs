using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>What a handler asks of its caller, once the pipeline let them in.</summary>
public sealed class CallerPermissionsTests
{
    [Test]
    [Arguments("widgets.widget.archive", true)]
    [Arguments("widgets.widget.nobody_has", false)]
    public async Task Caller_HoldsWhatTheyWereGranted_AndNothingElse(string permission, bool holds)
    {
        await using var harness = new PipelineHarness();

        await Assert.That(await AskAsync(harness, permission)).IsEqualTo(holds);
    }

    [Test]
    public async Task ThePlatform_HoldsThemAll()
    {
        await using var harness = new PipelineHarness();

        await Assert.That(await AskAsync(harness, "widgets.widget.nobody_has", TestPrincipal.System)).IsTrue();
    }

    /// <summary>They were let in, and then nobody could say: they see what everybody does.</summary>
    [Test]
    public async Task AuthorizerThatBreaks_GrantsNothing()
    {
        await using var harness = new PipelineHarness();

        await Assert.That(await AskAsync(harness, "widgets.widget.archive", breaks: true)).IsFalse();
    }

    private static async Task<bool?> AskAsync(
        PipelineHarness harness,
        string permission,
        TestPrincipal? principal = null,
        bool breaks = false
    )
    {
        bool? holds = null;
        await harness.Pipeline.RunAsync(
            PipelineHarness.Invocation<GetWidget, GetWidgetHandler>(principal, TriggerKind.Subscriber),
            async (scope, token) =>
            {
                harness.Authorizer.Throws = breaks;
                holds = await scope.Services.GetRequiredService<ICallerPermissions>().HoldAsync(permission, token);
                return Result.Success;
            },
            value => TriggerVerdict.Of(value),
            CancellationToken.None
        );
        return holds;
    }
}
