using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Application.Abstractions.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>Whether the principal of a run satisfies the policy of its message. It fails closed.</summary>
internal sealed class TriggerAuthorization(TimeProvider time, ILogger<TriggerPipeline> logger)
{
    public async ValueTask<TriggerStop?> CheckAsync(TriggerAttempt attempt, CancellationToken cancellationToken)
    {
        attempt.Steps.Add(TriggerStep.Authorization);
        return await RefusalOfAsync(attempt, cancellationToken) is { } status ? new(status) : null;
    }

    private async ValueTask<TriggerStatus?> RefusalOfAsync(TriggerAttempt attempt, CancellationToken cancellationToken)
    {
        var descriptor = attempt.Descriptor;
        var principal = attempt.Invocation.Principal;
        if (descriptor.Policy is not { } policy)
            return TriggerStatus.Forbidden;

        // The system principal satisfies every policy, but an HTTP request never runs as the system principal.
        if (principal.Kind == PrincipalKind.System)
            return descriptor.Kind == TriggerKind.Endpoint ? TriggerStatus.Forbidden : null;

        if (policy is SystemAttribute)
            return TriggerStatus.Forbidden;

        if (principal.Kind == PrincipalKind.Anonymous && policy is not (PublicAttribute or WebhookAttribute))
            return TriggerStatus.Unauthenticated;

        // What is one's own is found by the id of an account, which is a UUID. A made-up session of development may
        // hold a name instead: it is nobody's.
        if (policy is SelfAttribute && !Guid.TryParse(principal.SubjectId, out _))
            return TriggerStatus.Unauthenticated;

        // What is one's own needs no permission, so nobody is asked.
        if (policy is not SelfAttribute && !await IsAllowedAsync(attempt, policy, cancellationToken))
            return TriggerStatus.Forbidden;

        // Asked last: whoever may not do it is not sent to prove who they are for nothing.
        return descriptor.RequiresStepUp && !IsProven(principal) ? TriggerStatus.ReauthenticationRequired : null;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Authorization fails closed on any error; the exception is logged."
    )]
    private async ValueTask<bool> IsAllowedAsync(
        TriggerAttempt attempt,
        PolicyAttribute policy,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return await attempt
                .Services.GetRequiredService<IAuthorizer>()
                .IsAllowedAsync(
                    new(attempt.Invocation.Principal, policy, attempt.Descriptor.Message),
                    cancellationToken
                );
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.AuthorizerFailed(logger, exception, attempt.Descriptor.Name);
            attempt.IsAuthorizerBroken = true;
            return false;
        }
    }

    /// <summary>
    /// Another replica's clock may run a little ahead, so a proof of the near future counts, and no other.
    /// </summary>
    private bool IsProven(ICurrentPrincipal principal) =>
        principal.ProvenAt is { } provenAt && (time.GetUtcNow() - provenAt).Duration() < StepUpAttribute.Window;
}
