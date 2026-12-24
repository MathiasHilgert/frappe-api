using Frappe.Platform.Primitives;

namespace Frappe.Platform.Triggers;

/// <summary>How the pipeline reads the value a trigger body returned: commit or roll back.</summary>
/// <param name="IsSuccess">Whether the unit of work commits.</param>
/// <param name="ErrorCode">The error code of a failure, when there is one.</param>
/// <param name="IsFault">Whether the failure is ours and not the caller's: it counts against the objectives.</param>
/// <param name="IsMalformed">Whether what was asked makes no sense: nothing was tried.</param>
/// <param name="IsRefused">Whether the caller asked for something they may not: it is recorded as any other refusal.</param>
public readonly record struct TriggerVerdict(
    bool IsSuccess,
    string? ErrorCode,
    bool IsFault = false,
    bool IsMalformed = false,
    bool IsRefused = false
)
{
    public static TriggerVerdict Of(IOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (outcome.IsSuccess)
            return new(IsSuccess: true, ErrorCode: null);

        var error = outcome.Error;
        return new(
            IsSuccess: false,
            error.Code,
            IsFault: error.Kind == ErrorKind.Unavailable,
            IsMalformed: error.Kind == ErrorKind.Validation,
            IsRefused: error.Kind == ErrorKind.Forbidden
        );
    }
}
