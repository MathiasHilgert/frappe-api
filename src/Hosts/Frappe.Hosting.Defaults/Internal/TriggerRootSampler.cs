using System.Diagnostics;
using OpenTelemetry.Trace;

namespace Frappe.Hosting.Defaults.Internal;

/// <summary>
/// Decides which spans may start a trace. A trigger may (a request, a message, a job run); a client call may
/// not. A database query or a NATS request with no parent is the platform's own plumbing (an outbox poll, a
/// health check, a reconnect) and would bury real traces under thousands of one-span ones.
/// </summary>
internal sealed class TriggerRootSampler : Sampler
{
    public override SamplingResult ShouldSample(in SamplingParameters samplingParameters) =>
        new(
            samplingParameters.Kind is ActivityKind.Client or ActivityKind.Producer
                ? SamplingDecision.Drop
                : SamplingDecision.RecordAndSample
        );
}
