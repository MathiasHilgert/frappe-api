using System.Text.Json;
using System.Text.Json.Serialization;
using Frappe.Hosting.Defaults.Internal.Http;
using Frappe.Hosting.Defaults.Internal.Http.OpenApi;
using Frappe.Hosting.Defaults.Internal.Identity;
using Frappe.Hosting.Defaults.Internal.RateLimiting;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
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

        services.TryAddSingleton<ErrorTitles>();
        services.AddProblemDetails(problems => problems.CustomizeProblemDetails = Problems.Complete);

        // After the framework's own, which is asked first.
        services.AddSingleton<IProblemDetailsWriter, ProblemWriter>();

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
            .Configure<IOptions<ApiOptions>>((limiter, api) => RateLimitSetup.Configure(limiter, api.Value));
        services
            .AddOptions<ForwardedHeadersOptions>()
            .Configure<IOptions<ApiOptions>>((forwarded, api) => Trust(forwarded, api.Value));
    }

    public static void UseFrappeApi(this WebApplication app)
    {
        // First, so everything after it sees where the request really comes from.
        app.UseForwardedHeaders();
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
        app.Use(Authentication.RefuseAsync);
        app.Use(BodyEncoding.RunAsync);
    }

    /// <summary>JSON, tenant resolution and who the caller is.</summary>
    private static void AddHttpConventions(IServiceCollection services, IConfiguration configuration)
    {
        services.ConfigureHttpJsonOptions(json =>
        {
            // camelCase properties come with the web defaults; a state is one camelCase string, never a number.
            json.SerializerOptions.Converters.Add(
                new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
            );
            json.SerializerOptions.Converters.Add(new TypedIdJsonConverterFactory());

            // A number is a number: the web defaults would also read "4", and the document would say so.
            json.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;

            // A field that nobody reads is a mistake of the caller. Ignored, a misspelled edit would answer that it was
            // made.
            json.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;

            // Nor is there a right one of two values for one field: another reader of the same body could take the
            // other.
            json.SerializerOptions.AllowDuplicateProperties = false;
        });

        // A request the framework cannot read is answered by the platform, the same way in every environment:
        // the default would throw in Development and answer an empty 400 elsewhere.
        services.Configure<RouteHandlerOptions>(routes => routes.ThrowOnBadRequest = false);

        services.TryAddSingleton<ITenantResolver, RouteTenantResolver>();
        services.AddSingleton<IAuthenticator, DevelopmentAuthenticator>();
    }

    /// <summary>
    /// Where a request comes from, and whether it came over TLS, is what the last proxy says only when that proxy is
    /// one of ours. The header of anyone else is ignored: a caller that could name its own address would have a
    /// rate limit of its own for each address it made up. The chain is read from the nearest proxy outwards and
    /// stops at the first address nobody vouches for, which is the caller.
    /// </summary>
    private static void Trust(ForwardedHeadersOptions forwarded, ApiOptions api)
    {
        // The framework trusts the machine itself by default; here only what the setting names is trusted.
        forwarded.KnownProxies.Clear();
        forwarded.KnownIPNetworks.Clear();
        foreach (var proxy in api.TrustedProxies)
        {
            if (TrustedProxy.TryParse(proxy, out var network))
                forwarded.KnownIPNetworks.Add(network);
        }

        // With nobody named the framework would believe everybody, so the headers are not read at all.
        forwarded.ForwardedHeaders =
            forwarded.KnownIPNetworks.Count == 0
                ? ForwardedHeaders.None
                : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        forwarded.ForwardLimit = null;
    }
}
