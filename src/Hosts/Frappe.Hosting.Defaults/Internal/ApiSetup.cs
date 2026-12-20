using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Frappe.Hosting.Defaults.Internal.Http;
using Frappe.Hosting.Defaults.Internal.Http.OpenApi;
using Frappe.Hosting.Defaults.Internal.Identity;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Frappe.Hosting.Defaults.Internal;

/// <summary>What only the Api host has: the HTTP edge and its security defaults.</summary>
internal static class ApiSetup
{
    public static void AddFrappeApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ApiOptions>().Bind(configuration.GetSection(ApiOptions.Section)).ValidateOnStart();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IValidateOptions<ApiOptions>, ApiOptionsValidator>());

        services.AddProblemDetails(problems => problems.CustomizeProblemDetails = Problems.Complete);

        services
            .AddOptions<KestrelServerOptions>()
            .Configure<IOptions<ApiOptions>>(
                (kestrel, api) =>
                {
                    kestrel.AddServerHeader = false;
                    kestrel.Limits.MaxRequestBodySize = api.Value.MaxRequestBodyBytes;
                }
            );

        AddHttpConventions(services, configuration);
        services.AddApiDescription();
        services.AddCors();
        services
            .AddOptions<CorsOptions>()
            .Configure<IOptions<ApiOptions>>(
                (cors, api) =>
                    cors.AddDefaultPolicy(policy =>
                        // A browser hides from a page every header that is not named here, and a client acts on these:
                        // the version it edits, where what it created is, and how long to wait.
                        policy
                            .WithOrigins([.. api.Value.AllowedOrigins])
                            .AllowAnyHeader()
                            .AllowAnyMethod()
                            .WithExposedHeaders(HeaderNames.ETag, HeaderNames.Location, HeaderNames.RetryAfter)
                    )
            );

        services.AddRateLimiter(_ => { });
        services
            .AddOptions<RateLimiterOptions>()
            .Configure<IOptions<ApiOptions>>((limiter, api) => Configure(limiter, api.Value));
    }

    public static void UseFrappeApi(this WebApplication app)
    {
        app.Use(LocaleNegotiation.RunAsync);
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        if (!app.Environment.IsDevelopment())
        {
            app.UseHsts();
            app.UseHttpsRedirection();
        }

        app.Use(
            (context, next) =>
            {
                // Written as the response starts, so they survive whatever rewrites it on the way out: the
                // exception handler clears every header before it answers.
                context.Response.OnStarting(() =>
                {
                    var headers = context.Response.Headers;
                    headers.XContentTypeOptions = "nosniff";
                    headers.XFrameOptions = "DENY";
                    headers["Referrer-Policy"] = "no-referrer";
                    return Task.CompletedTask;
                });
                return next(context);
            }
        );
        app.UseCors();
        app.Use(Authentication.RunAsync);
        app.Use(Idempotency.BufferAsync);
        app.UseRateLimiter();
    }

    /// <summary>JSON, tenant resolution and who the caller is.</summary>
    private static void AddHttpConventions(IServiceCollection services, IConfiguration configuration)
    {
        services.ConfigureHttpJsonOptions(json =>
        {
            // camelCase properties come with the web defaults; a state is one camelCase string, never a number.
            json.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
            json.SerializerOptions.Converters.Add(new TypedIdJsonConverterFactory());

            // A number is a number: the web defaults would also read "4", and the document would say so.
            json.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
        });

        // A request the framework cannot read is answered by the platform, the same way in every environment:
        // the default would throw in Development and answer an empty 400 elsewhere.
        services.Configure<RouteHandlerOptions>(routes => routes.ThrowOnBadRequest = false);

        services.TryAddSingleton<ITenantResolver, RouteTenantResolver>();
        services.AddSingleton<IAuthenticator, DevelopmentAuthenticator>();

        // Registered after the pipeline's deny-by-default, so it is the Api's authorizer until an access module
        // registers its own.
        services.AddSingleton<IAuthorizer, DefaultAuthorizer>();
    }

    /// <summary>
    /// One limiter for every request. The endpoint chooses the policy by name; the caller is the partition, so
    /// one caller exhausting its window never slows another. The strict window is also one per module: a module
    /// that marks a route as strict takes nothing from the strict routes of another.
    /// </summary>
    private static void Configure(RateLimiterOptions limiter, ApiOptions api)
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
            return RateLimitPartition.GetFixedWindowLimiter(
                $"{window}:{Caller(context)}",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limit.PermitLimit,
                    Window = limit.Window,
                    QueueLimit = 0,
                }
            );
        });

        // The names exist as policies so an endpoint can ask for one; the global limiter is what enforces them.
        limiter.AddPolicy(RateLimitPolicies.Default, _ => RateLimitPartition.GetNoLimiter(string.Empty));
        limiter.AddPolicy(RateLimitPolicies.Strict, _ => RateLimitPartition.GetNoLimiter(string.Empty));
    }

    /// <summary>The tenant and the user of the request, or its address when it has no session.</summary>
    private static string Caller(HttpContext context)
    {
        var tenant = context.GetRouteValue(TenantRoutes.Parameter) as string;
        return context.User.FindFirst(Authentication.SubjectClaim)?.Value is { Length: > 0 } subject
            ? $"tenant:{tenant}:user:{subject}"
            : $"tenant:{tenant}:address:{context.Connection.RemoteIpAddress}";
    }

    private static async ValueTask RejectAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var response = context.HttpContext.Response;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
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
