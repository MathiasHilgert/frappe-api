using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Application.Abstractions.Authorization;
using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Triggers.Internal;

internal sealed partial class CallerPermissions(
    ExecutionState state,
    IAuthorizer authorizer,
    ILogger<CallerPermissions> logger
) : ICallerPermissions
{
    private readonly Dictionary<string, bool> _answers = new(StringComparer.Ordinal);

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Authorization fails closed on any error; the exception is logged."
    )]
    public async ValueTask<bool> HoldAsync(string permission, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        if (state is not { Principal: { Kind: PrincipalKind.User } principal, Message: { } message })
            return state.Kind == PrincipalKind.System;

        if (_answers.TryGetValue(permission, out var known))
            return known;

        try
        {
            return _answers[permission] = await authorizer.IsAllowedAsync(
                new(principal, new PermissionAttribute(permission), message),
                cancellationToken
            );
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Log.NotAnswered(logger, exception, permission);
            return false;
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "Nobody could say whether the caller holds {Permission}: they are answered as if they did not."
        )]
        public static partial void NotAnswered(ILogger logger, Exception exception, string permission);
    }
}
