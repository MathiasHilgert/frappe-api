using System.Data.Common;
using Frappe.Platform.Scheduling.Quartz.Internal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Quartz;

namespace Frappe.Platform.Scheduling.Quartz;

public static class QuartzSchedulingServiceCollectionExtensions
{
    /// <summary>The prefix of the job store's tables, which the Migrator creates.</summary>
    private const string TablePrefix = "platform.qrtz_";

    /// <summary>The name Quartz gives the data source of a scheduler that names none.</summary>
    private const string DataSource = "quartz";

    /// <summary>One for each job that may run at once, and a few for what watches the cluster.</summary>
    private const int MostConnections = 15;

    /// <summary>
    /// Registers the clock: a clustered Quartz scheduler over PostgreSQL that fires every job of the catalog. Only
    /// the Jobs host calls this.
    /// </summary>
    public static IServiceCollection AddFrappeScheduler(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SchedulerOptions.Section);
        services.AddOptions<SchedulerOptions>().Bind(section).ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<SchedulerOptions>, SchedulerOptionsValidator>()
        );
        services.AddFrappeJobLauncher();

        services.AddQuartz(quartz =>
        {
            quartz.ConfigureScheduler(scheduler =>
            {
                scheduler.InstanceName = "frappe";

                // Never "AUTO": set through these options it stays literal, every node gets the same id, and one
                // node then recovers work that another is still doing.
                scheduler.InstanceId = $"{Environment.MachineName}-{Guid.CreateVersion7():N}";
            });
            quartz.UsePersistentStore(store =>
            {
                store.UsePostgres(_ => { });
                store.UseSystemTextJsonSerializer();
                store.UseClustering();
            });
        });

        // Read when the host starts, not while it registers services: configuration is complete only then.
        services
            .AddOptions<DataSourceOptions>(DataSource)
            .Configure<IOptions<SchedulerOptions>>(
                (store, scheduler) => store.ConnectionString = WithALimit(scheduler.Value.ConnectionString)
            );
        services
            .AddOptions<ClusteringOptions>()
            .Configure<IOptions<SchedulerOptions>>(
                (cluster, scheduler) =>
                {
                    cluster.CheckinInterval = scheduler.Value.CheckinInterval;
                    cluster.CheckinMisfireThreshold = scheduler.Value.CheckinTolerance;
                }
            );
        services.Configure<AdoJobStoreOptions>(store =>
        {
            store.TablePrefix = TablePrefix;
            store.StoreJobDataAsStrings = true;

            // Otherwise the threads that watch the cluster keep the process alive after the host ended, for as long as
            // the database does not answer them.
            store.UseBackgroundThreads = true;
        });

        // In this order: the stored schedules match the code before the clock starts.
        services.AddHostedService<ScheduleSynchronizer>();
        services.Configure<QuartzHostedServiceOptions>(hosted => hosted.WaitForJobsToComplete = true);
        services.TryAddSingleton<QuartzHostedService>();
        services.AddHostedService<StoppableClock>();
        return services;
    }

    /// <summary>The database has a number of connections for every host: the clock never takes them all.</summary>
    private static string WithALimit(string connectionString) =>
        new DbConnectionStringBuilder
        {
            ConnectionString = connectionString,
            ["Maximum Pool Size"] = MostConnections,
        }.ConnectionString;
}
