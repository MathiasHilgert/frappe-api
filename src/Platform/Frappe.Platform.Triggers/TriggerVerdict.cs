using Frappe.Platform.Primitives;

namespace Frappe.Platform.Triggers;

/// <summary>How the pipeline reads the value a trigger body returned: commit or roll back.</summary>
/// <param name="IsSuccess">Whether the unit of work commits.</param>
/// <param name="ErrorCode">The error code of a failure, when there is one.</param>
/// <param name="IsFault">Whether the failure is ours and not the caller's: it counts against the objectives.</param>
public readonly record struct TriggerVerdict(bool IsSuccess, string? ErrorCode, bool IsFault = false)
{
    public static TriggerVerdict Of(IOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        return outcome.IsSuccess
            ? new(IsSuccess: true, ErrorCode: null)
            : new(IsSuccess: false, outcome.Error.Code, outcome.Error.Kind == ErrorKind.Unavailable);
    }
}
