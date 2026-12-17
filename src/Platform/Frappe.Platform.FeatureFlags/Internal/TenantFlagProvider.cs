using Frappe.Platform.Application.Abstractions.Caching;
using Frappe.Platform.Application.Abstractions.Features;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.DependencyInjection;
using OpenFeature;
using OpenFeature.Constant;
using OpenFeature.Model;

namespace Frappe.Platform.FeatureFlags.Internal;

/// <summary>
/// The in-house OpenFeature provider: one switch per tenant and flag, kept in PostgreSQL and read through the
/// cache. Replacing it with flagd or Unleash changes this class and nothing else.
/// </summary>
internal sealed class TenantFlagProvider : FeatureProvider
{
    /// <summary>How long a change can take to be seen: nothing announces it.</summary>
    internal static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(30);

    public override Metadata GetMetadata() => new("frappe-tenant-flags");

    public override async Task<ResolutionDetails<bool>> ResolveBooleanValueAsync(
        string flagKey,
        bool defaultValue,
        EvaluationContext? context = null,
        CancellationToken cancellationToken = default
    )
    {
        if (
            context is null
            || !context.TryGetValue(EvaluationKeys.Tenant, out var value)
            || !Guid.TryParse(value?.AsString, out var tenant)
        )
            return new(flagKey, defaultValue, ErrorType.InvalidContext, errorMessage: "The context has no tenant.");

        var enabled = await EnabledAsync(new TenantId(tenant), cancellationToken);
        return enabled.Contains(flagKey, StringComparer.Ordinal)
            ? new(flagKey, value: true, reason: Reason.TargetingMatch)
            : new(flagKey, defaultValue, reason: Reason.Default);
    }

    public override Task<ResolutionDetails<string>> ResolveStringValueAsync(
        string flagKey,
        string defaultValue,
        EvaluationContext? context = null,
        CancellationToken cancellationToken = default
    ) => Unsupported(flagKey, defaultValue);

    public override Task<ResolutionDetails<int>> ResolveIntegerValueAsync(
        string flagKey,
        int defaultValue,
        EvaluationContext? context = null,
        CancellationToken cancellationToken = default
    ) => Unsupported(flagKey, defaultValue);

    public override Task<ResolutionDetails<double>> ResolveDoubleValueAsync(
        string flagKey,
        double defaultValue,
        EvaluationContext? context = null,
        CancellationToken cancellationToken = default
    ) => Unsupported(flagKey, defaultValue);

    public override Task<ResolutionDetails<Value>> ResolveStructureValueAsync(
        string flagKey,
        Value defaultValue,
        EvaluationContext? context = null,
        CancellationToken cancellationToken = default
    ) => Unsupported(flagKey, defaultValue);

    private static Task<ResolutionDetails<T>> Unsupported<T>(string flagKey, T defaultValue) =>
        Task.FromResult(
            new ResolutionDetails<T>(
                flagKey,
                defaultValue,
                ErrorType.TypeMismatch,
                errorMessage: "A flag is on or off."
            )
        );

    private static async Task<IReadOnlyList<string>> EnabledAsync(TenantId tenant, CancellationToken cancellationToken)
    {
        var services = EvaluationScope.Services;
        return await services
            .GetRequiredService<ICache>()
            .GetOrCreateAsync(
                CacheKeys.InTenant(tenant, "platform.feature-flags"),
                token => services.GetRequiredService<IFeatureFlagStore>().ListEnabledAsync(tenant, token),
                Lifetime,
                cancellationToken
            );
    }
}
