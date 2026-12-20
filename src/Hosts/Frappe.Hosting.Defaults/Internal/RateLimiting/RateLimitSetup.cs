using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Frappe.Hosting.Defaults.Internal.Http;
using Frappe.Platform.Caching;
using Frappe.Platform.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosting.Defaults.Internal.RateLimiting;

/// <summary>
/// One limiter for every request. The endpoint chooses the policy by name; the caller is the partition, so one
/// caller exhausting its window never slows another. The strict window is also one per module: a module that marks
/// a route as strict takes nothing from the strict routes of another. The windows are counted once for every
/// replica, and slide: no stretch as long as the window lets through more than the limit.
/// </summary>
internal static class RateLimitSetup
{
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    public static void Configure(RateLimiterOptions limiter, ApiOptions api)
    {
        limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        limiter.OnRejected = RejectAsync;
        limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var policy = context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
            var strict = string.Equals(policy, RateLimitPolicies.Strict, StringComparison.Ordinal);
            var limit = strict ? api.StrictRateLimit : api.DefaultRateLimit;
            var window = strict
                ? $"{RateLimitPolicies.Strict}:{context.GetEndpoint()?.Metadata.GetMetadata<ModuleRoutes>()?.Module}"
                : RateLimitPolicies.Default;
            var shared = context.RequestServices.GetRequiredService<ISharedWindows>();
            var time = context.RequestServices.GetRequiredService<TimeProvider>();
            return RateLimitPartition.Get($"{window}:{Caller(context)}", name => new SharedWindowLimiter(
                shared,
                name,
                WindowsOf(limit),
                () => Alone(limit),
                time
            ));
        });

        // The names exist as policies so an endpoint can ask for one; the global limiter is what enforces them.
        limiter.AddPolicy(RateLimitPolicies.Default, _ => RateLimitPartition.GetNoLimiter(string.Empty));
        limiter.AddPolicy(RateLimitPolicies.Strict, _ => RateLimitPartition.GetNoLimiter(string.Empty));
    }

    /// <summary>The window of the policy and, when it has one, its budget of the day.</summary>
    private static SharedWindow[] WindowsOf(RateLimitOptions limit)
    {
        SharedWindow window = new(limit.PermitLimit, limit.Window, Slides: true);
        return limit.DailyPermitLimit is { } daily ? [window, new(daily, Day, Slides: false)] : [window];
    }

    /// <summary>What one replica counts with while the shared windows do not answer: the window, and no day.</summary>
    private static SlidingWindowRateLimiter Alone(RateLimitOptions limit) =>
        new(
            new SlidingWindowRateLimiterOptions
            {
                PermitLimit = limit.PermitLimit,
                Window = limit.Window,
                SegmentsPerWindow = 6,
                QueueLimit = 0,
            }
        );

    /// <summary>
    /// The business and the user of a request with a session, or its address alone with none. Nobody has checked the
    /// business of a request with no session, so it is not part of who the caller is: a caller that made one up for
    /// each request would get a window for each.
    /// </summary>
    private static string Caller(HttpContext context) =>
        context.User.FindFirst(Authentication.SubjectClaim)?.Value is { Length: > 0 } subject
            ? $"tenant:{context.GetRouteValue(TenantRoutes.Parameter) as string}:user:{subject}"
            : $"address:{Origin(context.Connection.RemoteIpAddress)}";

    /// <summary>
    /// Where a request comes from. A network hands a subscriber a whole /64 of IPv6 addresses, so the /64 is the
    /// origin: a caller that took a new address for each request would get a window for each.
    /// </summary>
    private static string Origin(IPAddress? address)
    {
        if (address is null)
            return string.Empty;

        if (address.IsIPv4MappedToIPv6)
            return address.MapToIPv4().ToString();

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
            return address.ToString();

        Span<byte> bytes = stackalloc byte[16];
        address.TryWriteBytes(bytes, out _);
        bytes[8..].Clear();
        return $"{new IPAddress(bytes)}/64";
    }

    private static async ValueTask RejectAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var response = context.HttpContext.Response;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            // Rounded up: a caller that waits what it was told is answered.
            response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(
                CultureInfo.InvariantCulture
            );
        }

        var problem = ErrorProblems.Problem(
            StatusCodes.Status429TooManyRequests,
            ErrorProblems.RateLimitedCode,
            detail: null
        );
        await context
            .HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>()
            .TryWriteAsync(new ProblemDetailsContext { HttpContext = context.HttpContext, ProblemDetails = problem });
    }
}
