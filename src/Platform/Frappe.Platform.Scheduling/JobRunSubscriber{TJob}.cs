using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Scheduling;

/// <summary>Runs a per-tenant job for one tenant, in the Worker, under the rules of every message.</summary>
/// <typeparam name="TJob">The job.</typeparam>
internal sealed class JobRunSubscriber<TJob>(IServiceProvider services) : ISubscriber<JobRunRequested<TJob>>
    where TJob : IJob
{
    public ValueTask<Result> Handle(
        IncomingMessage<JobRunRequested<TJob>> incoming,
        CancellationToken cancellationToken
    ) =>
        ActivatorUtilities
            .CreateInstance<TJob>(services)
            .Run(new JobContext(incoming.Payload.ScheduledAt), cancellationToken);
}
