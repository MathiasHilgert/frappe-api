using System.Diagnostics;
using Frappe.Hosting.Defaults.Internal;
using OpenTelemetry.Trace;

namespace Frappe.Hosts.IntegrationTests;

public sealed class TriggerRootSamplerTests
{
    private static readonly ParentBasedSampler Sampler = new(new TriggerRootSampler());

    [Test]
    [Arguments(ActivityKind.Server)]
    [Arguments(ActivityKind.Consumer)]
    [Arguments(ActivityKind.Internal)]
    public async Task Trigger_StartsATrace(ActivityKind kind)
    {
        var decision = Sampler.ShouldSample(Root(kind)).Decision;

        await Assert.That(decision).IsEqualTo(SamplingDecision.RecordAndSample);
    }

    [Test]
    [Arguments(ActivityKind.Client)]
    [Arguments(ActivityKind.Producer)]
    public async Task ClientCallWithNoParent_IsPlumbing_AndStartsNone(ActivityKind kind)
    {
        // An outbox poll, a health check query, a reconnect.
        var decision = Sampler.ShouldSample(Root(kind)).Decision;

        await Assert.That(decision).IsEqualTo(SamplingDecision.Drop);
    }

    [Test]
    public async Task ClientCallInsideATrace_IsPartOfIt()
    {
        var parent = new ActivityContext(
            ActivityTraceId.CreateRandom(),
            ActivitySpanId.CreateRandom(),
            ActivityTraceFlags.Recorded
        );

        var decision = Sampler
            .ShouldSample(new SamplingParameters(parent, parent.TraceId, "SELECT", ActivityKind.Client))
            .Decision;

        await Assert.That(decision).IsEqualTo(SamplingDecision.RecordAndSample);
    }

    private static SamplingParameters Root(ActivityKind kind) =>
        new(default, ActivityTraceId.CreateRandom(), "span", kind);
}
