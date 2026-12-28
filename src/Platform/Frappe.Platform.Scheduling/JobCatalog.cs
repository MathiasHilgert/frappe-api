using System.Reflection;
using System.Text.RegularExpressions;
using Frappe.Platform.Messaging;
using Frappe.Platform.Modules;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Scheduling;

/// <summary>
/// Every job of the modules loaded into the host and of the platform. Every host builds it at startup, so a job
/// that does not say when and for whom it runs fails there. Per-tenant jobs are subscribers as well: that is how
/// the Worker runs them.
/// </summary>
public sealed partial class JobCatalog : ISubscriberSource
{
    private readonly Dictionary<string, JobDescriptor> _jobs;

    public JobCatalog(IEnumerable<ModuleDescriptor> modules, IEnumerable<PlatformJob> platformJobs)
        : this([
            .. modules.SelectMany(module =>
                module
                    .Assemblies.SelectMany(assembly => assembly.GetTypes())
                    .Select(type => ((string?)module.Name, type))
            ),
            .. platformJobs.Select(job => ((string?)null, job.Type)),
        ]) { }

    /// <summary>Builds the catalog from an explicit list of types and the module each belongs to.</summary>
    internal JobCatalog(IReadOnlyList<(string? Module, Type Type)> types)
    {
        Jobs =
        [
            .. types
                .Where(found =>
                    found.Type is { IsClass: true, IsAbstract: false } && typeof(IJob).IsAssignableFrom(found.Type)
                )
                .Select(found => Describe(found.Module, found.Type, types.Select(other => other.Type))),
        ];
        var twice = Jobs.GroupBy(job => job.Name, StringComparer.Ordinal).FirstOrDefault(group => group.Count() > 1);
        if (twice is not null)
            throw new InvalidOperationException($"Two jobs share the name '{twice.Key}'.");

        _jobs = Jobs.ToDictionary(job => job.Name, StringComparer.Ordinal);
        Subscribers = [.. Jobs.Where(job => job.IsPerTenant).Select(Subscriber)];
    }

    public IReadOnlyList<JobDescriptor> Jobs { get; }

    public IEnumerable<SubscriberDescriptor> Subscribers { get; }

    public JobDescriptor? Find(string name) => _jobs.GetValueOrDefault(name);

    /// <summary>The private message that runs a per-tenant job. It is declared here, not by an attribute.</summary>
    internal static MessageDescriptor MessageOf(JobDescriptor job) =>
        new(
            typeof(JobRunRequested<>).MakeGenericType(job.Type),
            MessageKind.Internal,
            job.Module!,
            $"{MessageDescriptor.SubjectPrefix}.{job.Module}.{MessageDescriptor.InternalSegment}.job.{NameOf(job.Type)}"
        );

    private static JobDescriptor Describe(string? module, Type job, IEnumerable<Type> candidates)
    {
        var schedule = job.GetCustomAttribute<ScheduleAttribute>()
            ?? throw new InvalidOperationException($"{job.FullName} is a job with no [Schedule].");
        var visits = job.GetCustomAttribute<PerTenantAttribute>(inherit: false);
        var perTenant = visits is not null;
        if (perTenant == job.IsDefined(typeof(GlobalAttribute), inherit: false))
            throw new InvalidOperationException($"{job.FullName} must declare either [PerTenant] or [Global].");

        if (perTenant && module is null)
            throw new InvalidOperationException($"{job.FullName} belongs to no module, so it can only be [Global].");

        return new JobDescriptor
        {
            Name = $"{module ?? "platform"}.{NameOf(job)}",
            Type = job,
            Module = module,
            Cron = schedule.Cron,
            IsPerTenant = perTenant,
            IncludesClosed = visits is { IncludesClosed: true },
            Trigger = TriggerDescriptor.Dispatching(TriggerKind.Job, job, candidates) with { Module = module },
        };
    }

    private static SubscriberDescriptor Subscriber(JobDescriptor job)
    {
        var consumer = MessageCatalog.ConsumerName(job.Module!, job.Type);
        return new SubscriberDescriptor
        {
            Subscriber = typeof(JobRunSubscriber<>).MakeGenericType(job.Type),
            Message = MessageOf(job),
            Module = job.Module!,
            Consumer = consumer,
            Trigger = job.Trigger with
            {
                Consumer = consumer,
                AlreadyHandledCodes = job
                    .Type.GetCustomAttributes<AlreadyHandledAttribute>()
                    .Select(attribute => attribute.Code)
                    .ToHashSet(StringComparer.Ordinal),
            },
            RetryCodes = job
                .Type.GetCustomAttributes<RetryOnAttribute>()
                .Select(attribute => attribute.Code)
                .ToHashSet(StringComparer.Ordinal),
            LatestStateOnly = false,
        };
    }

    /// <summary><c>ArchiveStaleWidgetsJob</c> is <c>archive_stale_widgets</c>.</summary>
    private static string NameOf(Type job)
    {
        var name = job.Name.EndsWith("Job", StringComparison.Ordinal) ? job.Name[..^3] : job.Name;
        return string.Concat(WordStart().Replace(name, "_$0").Select(char.ToLowerInvariant));
    }

    [GeneratedRegex("(?<!^)[A-Z]", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WordStart();
}
