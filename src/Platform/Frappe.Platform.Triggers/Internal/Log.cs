using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Triggers.Internal;

internal static partial class Log
{
    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "The authorizer failed for trigger {Trigger}; the request is denied."
    )]
    public static partial void AuthorizerFailed(ILogger logger, Exception exception, string trigger);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "{Trigger} read what it was asked for and did not answer: the audit could not say who asked."
    )]
    public static partial void ReadNotRecorded(ILogger logger, string trigger);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "{Trigger} refused message {MessageId}, sent or due at {SentAt}: it is older than the provider's memory of its idempotency key."
    )]
    public static partial void KeyRetentionExceeded(
        ILogger logger,
        string trigger,
        string? messageId,
        DateTimeOffset sentAt
    );

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trigger {Trigger} did not run: {Port} is out of reach.")]
    public static partial void DependencyUnavailable(ILogger logger, string trigger, string port);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Trigger {Trigger} gave up: the database took too long, most likely because somebody else holds what it needs."
    )]
    public static partial void WaitedTooLong(ILogger logger, Exception exception, string trigger);

    /// <summary>Success says nothing here: it is on the trace and in the metrics.</summary>
    public static void Ended(ILogger logger, string trigger, TriggerStatus status, string? errorCode, bool isFault)
    {
        switch (status)
        {
            case TriggerStatus.Failed:
                Failed(logger, isFault ? LogLevel.Error : LogLevel.Information, trigger, errorCode);
                break;
            case TriggerStatus.Forbidden:
            case TriggerStatus.Unauthenticated:
            case TriggerStatus.ReauthenticationRequired:
                Denied(logger, trigger, status);
                break;
            default:
                break;
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Trigger {Trigger} failed with an unexpected exception.")]
    public static partial void TriggerFailed(ILogger logger, Exception exception, string trigger);

    [LoggerMessage(Message = "Trigger {Trigger} failed with {ErrorCode}; nothing was changed.")]
    private static partial void Failed(ILogger logger, LogLevel level, string trigger, string? errorCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Trigger {Trigger} was denied: {Status}.")]
    private static partial void Denied(ILogger logger, string trigger, TriggerStatus status);
}
