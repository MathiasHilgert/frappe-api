using System.Globalization;
using System.Threading.RateLimiting;
using Frappe.Hosting.Defaults.Internal.Http;
using Frappe.Platform.Caching;
using Frappe.Platform.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosting.Defaults.Internal.RateLimiting;

/// <summary>
/// One limiter for every request. The endpoint chooses the policy by name; the caller is the partition, so one
/// caller exhausting its window never slows another. The window of a named policy is also one per module: a module that
/// marks a route as strict takes nothing from the strict routes of another. The windows are counted once for every
/// replica, and slide: no stretch as long as the window lets through more than the limit.
/// </summary>
internal static class RateLimitSetup
{
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    public static void Configure(RateLimiterOptions limiter, ApiOptions api)
    {
        limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        limiter.OnRejected = RejectAsync;
        limiter.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        {
            var policy = context.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
            var (limit, window) = policy switch
            {
                RateLimitPolicies.Strict => (api.StrictRateLimit, OfModule(policy, context)),
                RateLimitPolicies.Mail => (api.MailRateLimit, OfModule(policy, context)),
                RateLimitPolicies.Metered => (api.MeteredRateLimit, OfModule(policy, context)),
                _ => (api.DefaultRateLimit, RateLimitPolicies.Default),
            };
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
        limiter.AddPolicy(RateLimitPolicies.Mail, _ => RateLimitPartition.GetNoLimiter(string.Empty));
        limiter.AddPolicy(RateLimitPolicies.Metered, _ => RateLimitPartition.GetNoLimiter(string.Empty));
    }

    private static string OfModule(string policy, HttpContext context) =>
        $"{policy}:{context.GetEndpoint()?.Metadata.GetMetadata<ModuleRoutes>()?.Module}";

    /// <summary>The window of the policy and, when it has them, its budgets of the hour and of the day.</summary>
    private static SharedWindow[] WindowsOf(RateLimitOptions limit)
    {
        List<SharedWindow> windows = [new(limit.PermitLimit, limit.Window, Slides: true)];
        if (limit.HourlyPermitLimit is { } hourly)
            windows.Add(new(hourly, Hour, Slides: true));

        if (limit.DailyPermitLimit is { } daily)
            windows.Add(new(daily, Day, Slides: false));

        return [.. windows];
    }

    /// <summary>What one replica counts with while the shared windows do not answer: the window, and no budget.</summary>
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
    /// The user of a request with a session, or its address with none. Nobody has checked yet that the business a
    /// request names exists or is the caller's, so it is not part of who the caller is: a caller that made one up for
    /// each request would get a window for each.
    /// </summary>
    private static string Caller(HttpContext context) =>
        context.User.FindFirst(Authentication.SubjectClaim)?.Value is { Length: > 0 } subject
            ? $"user:{subject}"
            : $"address:{RequestOrigin.Of(context)}";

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
