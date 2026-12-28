using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Scheduling;

/// <summary>
/// What a tick does in the Jobs host, whatever clock fired it: runs a global job, or asks the Worker to run a
/// per-tenant one in every active tenant.
/// </summary>
public sealed partial class JobLauncher(
    JobCatalog catalog,
    IJobLock locks,
    ITenantDirectory tenants,
    IOutboxStore outbox,
    ITriggerPipeline pipeline,
    TimeProvider time,
    ILogger<JobLauncher> logger
)
{
    /// <summary>How many tenants one transaction asks for.</summary>
    internal const int PageSize = 500;

    /// <summary>Runs one tick. Only a cancellation throws: the next tick is the retry of a failed one.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "A failed tick is logged, counted and alerted on; the clock goes on and the next tick runs."
    )]
    public async Task<JobOutcome> RunAsync(string name, DateTimeOffset scheduledAt, CancellationToken cancellationToken)
    {
        if (catalog.Find(name) is not { } job)
        {
            // During a deployment an old node can be given the tick of a job only the new version has.
            Log.Unknown(logger, name);
            return JobOutcome.Skipped;
        }

        var outcome = JobOutcome.Failed;
        try
        {
            outcome = await LaunchAsync(job, scheduledAt, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            Log.Failed(logger, exception, name, scheduledAt);
        }
        finally
        {
            JobTelemetry.Record(name, outcome);
        }

        return outcome;
    }

    /// <summary>
    /// The same for the same job, tenant and tick, so a tick that runs twice writes each message once. Version 8:
    /// a UUID whose bits the application defines.
    /// </summary>
    internal static Guid RunId(string job, TenantId? tenant, DateTimeOffset scheduledAt)
    {
        var name = string.Create(CultureInfo.InvariantCulture, $"{job}|{tenant}|{scheduledAt.UtcTicks}");
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(name)).AsSpan(0, 16);
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x80);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);
        return new Guid(bytes, bigEndian: true);
    }

    private static string? CodeOf(Result? result) => result is { IsFailure: true } ? result.Error.Code : null;

    private async Task<JobOutcome> LaunchAsync(
        JobDescriptor job,
        DateTimeOffset scheduledAt,
        CancellationToken cancellationToken
    )
    {
        var held = await locks.TryAcquireAsync(job.Name, cancellationToken);
        if (held is null)
        {
            Log.Skipped(logger, job.Name, scheduledAt);
            return JobOutcome.Skipped;
        }

        await using (held)
        {
            return job.IsPerTenant
                ? await FanOutAsync(job, scheduledAt, cancellationToken)
                : await RunGlobalAsync(job, scheduledAt, cancellationToken);
        }
    }

    private async Task<JobOutcome> FanOutAsync(
        JobDescriptor job,
        DateTimeOffset scheduledAt,
        CancellationToken cancellationToken
    )
    {
        using var activity = JobTelemetry.Source.StartActivity(job.Name);
        var message = JobCatalog.MessageOf(job);
        var payload = MessageJson.Serialize(Activator.CreateInstance(message.ClrType, scheduledAt)!);
        var run = RunId(job.Name, tenant: null, scheduledAt).ToString("D");
        var asked = 0;
        TenantId? last = null;
        while (true)
        {
            var page = job.IncludesClosed
                ? await tenants.ListKeptAsync(last, PageSize, cancellationToken)
                : await tenants.ListActiveAsync(last, PageSize, cancellationToken);
            if (page.Count > 0)
                await outbox.AppendAsync(
                    job.Module!,
                    [
                        .. page.Select(tenant => new OutboxMessage(
                            Envelope(job, message, tenant, run, scheduledAt),
                            payload
                        )),
                    ],
                    cancellationToken
                );

            asked += page.Count;
            if (page.Count < PageSize)
                break;

            last = page[^1];
        }

        Log.FannedOut(logger, job.Name, scheduledAt, asked);
        return JobOutcome.Completed;
    }

    /// <summary>
    /// Each tenant's run is its own trace and correlation: thousands of them under one tick would be unreadable.
    /// The tick is named as the cause.
    /// </summary>
    private MessageEnvelope Envelope(
        JobDescriptor job,
        MessageDescriptor message,
        TenantId tenant,
        string run,
        DateTimeOffset scheduledAt
    )
    {
        var id = RunId(job.Name, tenant, scheduledAt);
        return new MessageEnvelope
        {
            Id = id.ToString("D"),
            Source = $"{MessageDescriptor.SubjectPrefix}.{job.Module}",
            Type = message.Subject,
            Time = time.GetUtcNow(),
            TenantId = tenant,
            CorrelationId = id.ToString("N"),
            CausationId = run,
        };
    }

    private async Task<JobOutcome> RunGlobalAsync(
        JobDescriptor job,
        DateTimeOffset scheduledAt,
        CancellationToken cancellationToken
    )
    {
        var run = RunId(job.Name, tenant: null, scheduledAt);
        var outcome = await pipeline.RunAsync(
            new TriggerInvocation
            {
                Descriptor = job.Trigger,
                Principal = new JobPrincipal(),
                MessageId = run.ToString("D"),
                CorrelationId = run.ToString("N"),
            },
            (scope, token) =>
                ((IJob)ActivatorUtilities.CreateInstance(scope.Services, job.Type)).Run(
                    new JobContext(scheduledAt),
                    token
                ),
            value => TriggerVerdict.Of(value),
            cancellationToken
        );
        if (outcome.Status == TriggerStatus.Succeeded)
            return JobOutcome.Completed;

        Log.Refused(
            logger,
            job.Name,
            scheduledAt,
            outcome.Error?.Code ?? CodeOf(outcome.Value) ?? outcome.Status.ToString()
        );
        return JobOutcome.Failed;
    }

    private static partial class Log
    {
        [LoggerMessage(Level = LogLevel.Warning, Message = "No job is named {Job} in this host; its tick is skipped.")]
        public static partial void Unknown(ILogger logger, string job);

        [LoggerMessage(
            Level = LogLevel.Warning,
            Message = "{Job} skips its tick of {ScheduledAt}: another run has not finished."
        )]
        public static partial void Skipped(ILogger logger, string job, DateTimeOffset scheduledAt);

        [LoggerMessage(Level = LogLevel.Error, Message = "{Job} failed its tick of {ScheduledAt}.")]
        public static partial void Failed(ILogger logger, Exception exception, string job, DateTimeOffset scheduledAt);

        [LoggerMessage(Level = LogLevel.Error, Message = "{Job} failed its tick of {ScheduledAt} with {ErrorCode}.")]
        public static partial void Refused(ILogger logger, string job, DateTimeOffset scheduledAt, string errorCode);

        [LoggerMessage(
            Level = LogLevel.Information,
            Message = "{Job} asked for its tick of {ScheduledAt} in {Tenants} tenants."
        )]
        public static partial void FannedOut(ILogger logger, string job, DateTimeOffset scheduledAt, int tenants);
    }
}
