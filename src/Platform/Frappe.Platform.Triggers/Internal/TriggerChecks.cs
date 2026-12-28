using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>What has to hold before a handler runs. The first check that does not hold ends the run.</summary>
internal sealed class TriggerChecks(
    TriggerAuthorization authorization,
    TimeProvider time,
    ILogger<TriggerPipeline> logger
)
{
    public async ValueTask<TriggerStop?> RunAsync(TriggerAttempt attempt, CancellationToken cancellationToken)
    {
        await SettleLocaleAsync(attempt, cancellationToken);

        // The retention goes after the dedupe, so an old message whose effect is already recorded is still acknowledged.
        var stop = authorization.Check(attempt)
            ?? CheckDependencies(attempt)
            ?? await CheckInboxAsync(attempt, cancellationToken)
            ?? CheckKeyRetention(attempt);
        if (stop is null)
            ReadDeadline(attempt);

        return stop;
    }

    private static async ValueTask SettleLocaleAsync(TriggerAttempt attempt, CancellationToken cancellationToken)
    {
        if (attempt.Invocation.Locale is { } named)
        {
            attempt.State.Speak(new(named, attempt.Invocation.Reader ?? named), attempt.Invocation.TakenByDefault);
            return;
        }

        var resolver = attempt.Services.GetRequiredService<LocaleResolver>();
        var defaults = await resolver.DefaultsOfAsync(attempt.Invocation.Principal.TenantId, cancellationToken);
        attempt.State.Speak(defaults, LocaleDefaults.System | LocaleDefaults.Reader);
    }

    private static async ValueTask<TriggerStop?> CheckInboxAsync(
        TriggerAttempt attempt,
        CancellationToken cancellationToken
    )
    {
        if (attempt is not { Inbox: { } inbox, InboxKey: { } key })
            return null;

        attempt.Steps.Add(TriggerStep.InboxDedupe);
        return await inbox.IsProcessedAsync(key, cancellationToken) ? new(TriggerStatus.Duplicate) : null;
    }

    private TriggerStop? CheckDependencies(TriggerAttempt attempt)
    {
        attempt.Steps.Add(TriggerStep.RequiredDependencies);
        var health = attempt.Services.GetRequiredService<IDependencyHealth>();
        var unavailable = attempt.Descriptor.RequiredDependencies.FirstOrDefault(port => !health.IsAvailable(port));
        if (unavailable is null)
            return null;

        Log.DependencyUnavailable(logger, attempt.Descriptor.Name, unavailable.Name);
        return new(TriggerStatus.Failed, PlatformErrors.DependencyUnavailable);
    }

    /// <summary>A provider that forgot the key of a call would take its repetition for a new one.</summary>
    private TriggerStop? CheckKeyRetention(TriggerAttempt attempt)
    {
        if (
            attempt.Descriptor.KeyRetention is not { } retention
            || attempt.Invocation.SentAt is not { } sentAt
            || time.GetUtcNow() - sentAt <= retention
        )
            return null;

        Log.KeyRetentionExceeded(logger, attempt.Descriptor.Name, attempt.Invocation.MessageId, sentAt);
        return new(TriggerStatus.Failed, PlatformErrors.KeyRetentionExceeded);
    }

    /// <summary>A deadline that passed ends nothing here: the handler is told, and its state machine decides.</summary>
    private void ReadDeadline(TriggerAttempt attempt)
    {
        if (attempt.Invocation.ExpiresAt is not { } expiresAt)
            return;

        attempt.Steps.Add(TriggerStep.DeadlineCheck);
        attempt.IsExpired = time.GetUtcNow() >= expiresAt;
    }
}
