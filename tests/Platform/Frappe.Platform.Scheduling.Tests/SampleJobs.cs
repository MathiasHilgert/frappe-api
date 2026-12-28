using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;

namespace Frappe.Platform.Scheduling.Tests;

#pragma warning disable MA0048, SA1402, SA1649 // The sample jobs of these tests live together.

internal static class SampleCodes
{
    public const string LaterCode = "probes.later";
    public const string DoneCode = "probes.done";
}

[System]
internal sealed record Reconcile(DateTimeOffset AsOf) : ICommand<Result>;

internal abstract class SampleJob : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Result.Success);
}

[Schedule("0 */5 * * * ?"), PerTenant, RetryOn(SampleCodes.LaterCode), AlreadyHandled(SampleCodes.DoneCode)]
internal sealed class ReconcilePendingProbesJob(ICommandHandler<Reconcile, Result> handler) : IJob
{
    public ValueTask<Result> Run(JobContext context, CancellationToken cancellationToken) =>
        handler.Handle(new(context.ScheduledAt), cancellationToken);
}

[Schedule("0 0 * * * ?"), Global]
internal sealed class SweepJob : SampleJob;

[Schedule("0 0 * * * ?"), PerTenant]
internal sealed class Sweep : SampleJob;

[Schedule("0 0 * * * ?"), PerTenant(IncludesClosed = true)]
internal sealed class TidyJob : SampleJob;

[PerTenant]
internal sealed class UnscheduledJob : SampleJob;

[Schedule("0 0 * * * ?")]
internal sealed class UnscopedJob : SampleJob;

[Schedule("0 0 * * * ?"), PerTenant, Global]
internal sealed class TwiceScopedJob : SampleJob;
