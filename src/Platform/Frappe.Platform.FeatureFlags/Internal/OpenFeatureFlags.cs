using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Features;
using Microsoft.Extensions.Logging;
using OpenFeature.Constant;
using OpenFeature.Model;

namespace Frappe.Platform.FeatureFlags.Internal;

/// <summary>Asks OpenFeature about the tenant and the user of the current work.</summary>
internal sealed partial class OpenFeatureFlags(
    FlagClient flags,
    IServiceProvider services,
    ICurrentPrincipal principal,
    ILogger<OpenFeatureFlags> logger
) : IFeatureFlags
{
    public async ValueTask<bool> IsEnabledAsync(FeatureFlag flag, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(flag);
        var tenant = principal.TenantId?.ToString()
            ?? throw new InvalidOperationException($"'{flag}' is asked by work that belongs to no tenant.");

        var context = EvaluationContext
            .Builder()
            .SetTargetingKey(principal.SubjectId ?? tenant)
            .Set(EvaluationKeys.Tenant, tenant);
        if (principal.SubjectId is { } user)
            context.Set(EvaluationKeys.User, user);

        var client = await flags.GetAsync();
        EvaluationScope.Services = services;
        var details = await client.GetBooleanDetailsAsync(
            flag.Name,
            defaultValue: false,
            context.Build(),
            cancellationToken: cancellationToken
        );

        // OpenFeature swallows every exception, the one of a caller that went away included.
        cancellationToken.ThrowIfCancellationRequested();
        if (details.ErrorType != ErrorType.None)
            Log.Unreadable(logger, flag.Name, details.ErrorType, details.ErrorMessage);

        return details.Value;
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The flag {Flag} could not be read and counts as off: {ErrorType} {ErrorMessage}"
        )]
        public static partial void Unreadable(ILogger logger, string flag, ErrorType errorType, string? errorMessage);
    }
}
