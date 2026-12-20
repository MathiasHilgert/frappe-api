using Microsoft.Extensions.Http.Logging;
using Microsoft.Extensions.Logging;

namespace Frappe.Platform.Dependencies.Internal;

/// <summary>
/// What is logged of each call of a gateway, in place of what the HTTP client logs by default: the method, the
/// address as <see cref="GatewayRequests.RecordedAddress"/> gives it, the status and the time. Never a query, a
/// header, or a path its gateway said not to record.
/// </summary>
internal sealed partial class GatewayClientLogger(ILogger<GatewayClientLogger> logger) : IHttpClientLogger
{
    public object? LogRequestStart(HttpRequestMessage request)
    {
        if (!logger.IsEnabled(LogLevel.Information))
            return null;

        var address = GatewayRequests.RecordedAddress(request);
        Started(logger, request.Method.Method, address);
        return null;
    }

    public void LogRequestStop(
        object? context,
        HttpRequestMessage request,
        HttpResponseMessage response,
        TimeSpan elapsed
    )
    {
        if (!logger.IsEnabled(LogLevel.Information))
            return;

        var address = GatewayRequests.RecordedAddress(request);
        Stopped(logger, request.Method.Method, address, (int)response.StatusCode, elapsed.TotalMilliseconds);
    }

    // The type of the failure and nothing it says: a message may quote the address it could not reach.
    public void LogRequestFailed(
        object? context,
        HttpRequestMessage request,
        HttpResponseMessage? response,
        Exception exception,
        TimeSpan elapsed
    )
    {
        if (!logger.IsEnabled(LogLevel.Warning))
            return;

        var address = GatewayRequests.RecordedAddress(request);
        Failed(logger, request.Method.Method, address, exception.GetType().Name, elapsed.TotalMilliseconds);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Sending HTTP request {Method} {Address}")]
    private static partial void Started(ILogger logger, string method, string address);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Received HTTP response {Status} of {Method} {Address} after {Elapsed}ms"
    )]
    private static partial void Stopped(ILogger logger, string method, string address, int status, double elapsed);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "HTTP request {Method} {Address} failed with {Failure} after {Elapsed}ms"
    )]
    private static partial void Failed(ILogger logger, string method, string address, string failure, double elapsed);
}
