using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Localization;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers.Internal;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Platform.Triggers;

public static class TriggersServiceCollectionExtensions
{
    /// <summary>
    /// Registers the trigger pipeline with fail-closed defaults. An <see cref="IUnitOfWorkFactory"/> and an
    /// <see cref="IAuditRecorder"/> have no default: the persistence capability must provide them, or the host does not start.
    /// </summary>
    public static IServiceCollection AddFrappeTriggers(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddLogging();
        services.TryAddSingleton(KeptTime.Instance);
        services.TryAddSingleton<ITriggerPipeline, TriggerPipeline>();
        services.TryAddSingleton<TriggerTelemetry>();
        services.TryAddSingleton<TriggerChecks>();
        services.TryAddSingleton<TriggerAuthorization>();
        services.TryAddSingleton<TriggerAudit>();
        services.TryAddSingleton<ITriggerRetryStrategy, NoRetryStrategy>();
        services.TryAddSingleton<IDependencyHealth, AlwaysAvailable>();
        services.TryAddSingleton<IAuthorizer, DenyByDefaultAuthorizer>();

        services.AddOptions<LocalizationOptions>();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<LocalizationOptions>, LocalizationOptionsValidator>()
        );
        services.TryAddScoped<ITenantLocales, NoTenantLocales>();
        services.TryAddScoped<LocaleResolver>();
        services.TryAddSingleton<IKnownLanguages, ConfiguredLanguages>();

        services.TryAddScoped<ExecutionState>();
        services.TryAddScoped<ICurrentPrincipal>(provider => provider.GetRequiredService<ExecutionState>());
        services.TryAddScoped<ICallerPermissions, CallerPermissions>();
        services.TryAddScoped<ITriggerContext>(provider => provider.GetRequiredService<ExecutionState>());
        services.TryAddScoped<IAuditNote>(provider => provider.GetRequiredService<ExecutionState>());
        services.TryAddScoped<ICurrentLocale>(provider => provider.GetRequiredService<ExecutionState>());
        services.TryAddScoped<INewTenantLocale, NewTenantLocale>();
        services.TryAddScoped<IOncePerRun>(provider => provider.GetRequiredService<ExecutionState>());
        services.TryAddScoped<ICurrentRequestKey>(provider => provider.GetRequiredService<ExecutionState>());
        services.TryAddScoped<IUnitOfWorkState>(provider => provider.GetRequiredService<ExecutionState>());
        services.TryAddScoped<IUnitOfWorkScope, UnitOfWorkScope>();
        services.TryAddScoped<IWriteFirst, WriteFirst>();
        services.TryAddScoped<IAfterCommit, AfterCommit>();
        services.TryAddScoped<CacheKeys>();
        return services;
    }
}
