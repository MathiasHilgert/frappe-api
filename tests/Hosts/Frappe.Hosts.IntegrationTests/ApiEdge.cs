using System.Security.Cryptography;
using Frappe.Hosting.Defaults;
using Frappe.Hosting.Defaults.Internal.Http;
using Frappe.Platform.Http;
using Frappe.Platform.Modules;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// The Api host's bootstrap, line for line, plus a few endpoints to aim requests at: modules bring the real ones
/// later. Its database address answers nothing, so readiness is unhealthy here by design.
/// </summary>
internal sealed class ApiEdge : IAsyncDisposable
{
    public const string SecretDetail = "connection string of the vault";

    private readonly WebApplication _app;

    private ApiEdge(WebApplication app, HttpClient client)
    {
        _app = app;
        Client = client;
    }

    public HttpClient Client { get; }

    public IServiceProvider Services => _app.Services;

    public static async Task<ApiEdge> StartAsync(
        string environment = "Production",
        string address = "http://api.example.com",
        Action<Dictionary<string, string?>>? configure = null,
        Action<IServiceCollection>? services = null
    )
    {
        Dictionary<string, string?> settings = new(StringComparer.Ordinal)
        {
            ["Persistence:ConnectionString"] = "Host=127.0.0.1;Port=1;Username=nobody;Password=hunter2;Timeout=1",
            ["Localization:Supported:0"] = "es",
            ["Blobs:Endpoint"] = "http://127.0.0.1:1",
            ["Blobs:Bucket"] = "frappe",
            ["Blobs:AccessKey"] = "key",
            ["Blobs:SecretKey"] = "secret",
            ["Cache:ConnectionString"] = "127.0.0.1:1",
            ["PersonalData:Keys:k1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["PersonalData:CurrentKeyId"] = "k1",
            ["PersonalData:LookupKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["Webhooks:Keys:k1"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            ["Webhooks:CurrentKeyId"] = "k1",
        };
        configure?.Invoke(settings);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(settings);
        builder.WebHost.UseTestServer();
        builder.AddFrappeDefaults(HostRole.Api);
        builder.AddModules([]);
        builder.Services.AddSingleton<IStartupFilter, ConnectsFrom>();
        services?.Invoke(builder.Services);

        var app = builder.Build();
        app.MapFrappe();
        app.MapGet("/ok", () => "ok");
        app.MapGet("/gone", () => TypedResults.StatusCode(StatusCodes.Status410Gone));
        app.MapGet("/bad-gateway", () => TypedResults.StatusCode(StatusCodes.Status502BadGateway));
        app.MapGet("/unnamed", () => TypedResults.StatusCode(520));
        app.MapGet("/scheme", (HttpContext context) => context.Request.Scheme);
        app.MapGet("/whoami", (HttpContext context) => context.User.FindFirst("sub")?.Value ?? "anonymous");
        app.MapGet("/tenants/{businessId}/strict", () => "ok").RequireRateLimiting(RateLimitPolicies.Strict);
        MapLimitedRoutes(app);
        app.MapGet("/boom", string () => throw new InvalidOperationException(SecretDetail));
        app.MapGet("/leak", () =>
            TypedResults.Problem(detail: SecretDetail, statusCode: StatusCodes.Status500InternalServerError)
        );
        app.MapGet("/conflict", () =>
            TypedResults.Problem(Error.Conflict("hosts.sample.not_open", "Sample 7 is not open.").ToProblem())
        );

        try
        {
            await app.StartAsync();
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }

        var client = app.GetTestClient();
        client.BaseAddress = new Uri(address);
        return new ApiEdge(app, client);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }

    private static void MapLimitedRoutes(WebApplication app)
    {
        foreach (var policy in (string[])[RateLimitPolicies.Strict, RateLimitPolicies.Mail, RateLimitPolicies.Metered])
            app.MapGet($"/{policy}", () => "ok").RequireRateLimiting(policy);

        // What a module maps says whose it is; these say it themselves.
        (string Route, string Module)[] routes =
        [
            ("/kitchen/a", "Kitchen"),
            ("/kitchen/b", "Kitchen"),
            ("/orders/a", "Orders"),
        ];
        foreach (var (route, module) in routes)
        {
            app.MapGet(route, () => "ok")
                .RequireRateLimiting(RateLimitPolicies.Strict)
                .WithMetadata(new ModuleRoutes(module));
        }
    }
}
