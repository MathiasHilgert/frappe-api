using Frappe.Platform.Primitives;

namespace Frappe.Platform.Triggers.Internal;

/// <summary>The body of a trigger, and how to read what it returns.</summary>
/// <typeparam name="T">What the body returns.</typeparam>
internal sealed class TriggerWork<T>(
    Func<TriggerScope, CancellationToken, ValueTask<T>> body,
    Func<T, TriggerVerdict> verdict
)
{
    public async ValueTask<(T Value, TriggerVerdict Verdict)> RunAsync(
        TriggerAttempt attempt,
        CancellationToken cancellationToken
    )
    {
        attempt.Steps.Add(TriggerStep.Handler);
        var value = await body(new(attempt.Services, attempt.IsExpired, attempt.Number), cancellationToken);
        return (value, verdict(value));
    }

    /// <summary>Reads how a run ended. An error of the platform says more than the value the body left behind.</summary>
    public TriggerVerdict Read(TriggerOutcome<T> outcome)
    {
        var read = outcome.Value is null ? default : verdict(outcome.Value);
        return outcome.Error is { } error
            ? read with
            {
                ErrorCode = error.Code,
                IsFault = error.Kind == ErrorKind.Unavailable,
            }
            : read;
    }
}
