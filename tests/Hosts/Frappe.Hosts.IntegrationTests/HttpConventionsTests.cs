using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Frappe.Hosting.Defaults.Internal.Http;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Webhooks;
using Frappe.Platform.Modules;
using Frappe.Platform.Primitives;
using Frappe.Platform.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>What the Api host does for every module's endpoints, and what it refuses to do outside Development.</summary>
public sealed class HttpConventionsTests
{
    [Test]
    [Arguments("/openapi/v1.json")]
    [Arguments("/scalar/")]
    public async Task ApiDescription_IsServedInDevelopment_AndNowhereElse(string path)
    {
        await using var development = await ApiEdge.StartAsync("Development", "http://localhost");
        await using var production = await ApiEdge.StartAsync("Production", "https://api.example.com");

        using var served = await development.Client.GetAsync(new Uri(path, UriKind.Relative));
        using var hidden = await production.Client.GetAsync(new Uri(path, UriKind.Relative));

        await Assert.That(served.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(hidden.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task ApiDescription_NamesNoServer_AndHoldsOnlyVersionedRoutes()
    {
        await using var api = await ApiEdge.StartAsync("Development", "http://localhost");

        using var response = await api.Client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative));

        // The probes and the test routes of this host are not part of the public API.
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        await Assert.That(document.RootElement.TryGetProperty("servers", out _)).IsFalse();
        await Assert.That(document.RootElement.GetProperty("paths").EnumerateObject().Count()).IsEqualTo(0);
    }

    [Test]
    [Arguments("Development:Authentication")]
    [Arguments("Development:AllowAll")]
    public async Task DevelopmentStandIn_OutsideDevelopment_FailsTheStart(string setting)
    {
        var failure = await Assert
            .That(() => ApiEdge.StartAsync("Production", configure: settings => settings[setting] = "true"))
            .Throws<OptionsValidationException>();

        await Assert.That(failure!.Message).Contains(setting);
    }

    [Test]
    [Arguments("Development:Authentication")]
    [Arguments("Development:AllowAll")]
    public async Task DevelopmentStandIn_InDevelopment_Starts(string setting)
    {
        await using var api = await ApiEdge.StartAsync("Development", "http://localhost", settings =>
            settings[setting] = "true"
        );

        using var response = await api.Client.GetAsync(new Uri("/ok", UriKind.Relative));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Arguments(true, "alice")]
    [Arguments(false, null)]
    public async Task DevelopmentCredential_IsASession_OnlyWhereTheSchemeIsOn(bool enabled, string? expected)
    {
        await using var api = await ApiEdge.StartAsync("Development", "http://localhost", settings =>
            settings["Development:Authentication"] = enabled ? "true" : "false"
        );
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/whoami", UriKind.Relative));
        request.Headers.Authorization = new AuthenticationHeaderValue("Development", "alice");

        using var response = await api.Client.SendAsync(request);

        // A credential nobody accepts is a 401; it is never read as "no credential".
        if (expected is null)
        {
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        }
        else
        {
            await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo(expected);
        }
    }

    [Test]
    public async Task WebhookEndpointWithNoVerifier_FailsTheStart()
    {
        var failure = await Assert
            .That(() =>
                ApiEdge.StartAsync(services: services =>
                    services.AddSingleton(new ModuleDescriptor("testing", [typeof(OrphanWebhookEndpoint).Assembly]))
                )
            )
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(nameof(OrphanWebhookEndpoint));
        await Assert.That(failure.Message).Contains("IWebhookVerifier");
    }

    [Test]
    [Arguments(typeof(OrphanWebhookEndpoint), "Orphan", "kebab-case")]
    [Arguments(typeof(OrphanWebhookEndpoint), "mercado_pago", "kebab-case")]
    [Arguments(typeof(BrokenEndpoint), "orphan", "<Provider>WebhookEndpoint")]
    [Arguments(typeof(OrphanWebhookEndpoint), "orphan", "More than one")]
    [Arguments(typeof(OrphanWebhookEndpoint), "orphan", nameof(IWebhookTranslator))]
    public async Task WebhookEndpoint_ThatBreaksAConvention_IsRefused(Type type, string provider, string named)
    {
        HashSet<string> verified = new(StringComparer.Ordinal) { "orphan" };
        HashSet<string> mapped = new(StringComparer.Ordinal);
        HashSet<string> translated = new(StringComparer.Ordinal) { "orphan" };
        if (string.Equals(named, "More than one", StringComparison.Ordinal))
            mapped.Add("orphan");
        if (string.Equals(named, nameof(IWebhookTranslator), StringComparison.Ordinal))
            translated.Clear();

        var failure = await Assert
            .That(() => WebhookEndpoints.Check(type, provider, verified, translated, mapped))
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(named);
    }

    [Test]
    public async Task WebhookPort_RegisteredTwiceForAProvider_IsRefused()
    {
        var failure = await Assert
            .That(() => WebhookEndpoints.Once(nameof(IWebhookVerifier), ["acme", "orphan", "acme"]))
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("acme");
    }

    [Test]
    [Arguments("orphan")]
    public async Task WebhookEndpoint_ThatFollowsTheConventions_IsAccepted(string provider)
    {
        HashSet<string> verified = new(StringComparer.Ordinal) { provider };
        HashSet<string> mapped = new(StringComparer.Ordinal);

        WebhookEndpoints.Check(typeof(OrphanWebhookEndpoint), provider, verified, verified, mapped);

        await Assert.That(mapped).Contains(provider);
    }

    [Test]
    [Arguments("Webhooks:CurrentKeyId", "", "CurrentKeyId")]
    [Arguments("Webhooks:CurrentKeyId", "k2", "k2")]
    [Arguments("Webhooks:Keys:k1", "c2hvcnQ=", "Keys:k1")]
    [Arguments("Webhooks:Keys:k1", "not base64", "Keys:k1")]
    public async Task WebhookKeyThatCannotBeUsed_FailsTheStart(string setting, string value, string named)
    {
        var failure = await Assert
            .That(() => ApiEdge.StartAsync(configure: settings => settings[setting] = value))
            .Throws<OptionsValidationException>();

        await Assert.That(failure!.Message).Contains(named);
    }

    [Test]
    public async Task EndpointThatCallsNoHandler_FailsTheStart()
    {
        var failure = await Assert
            .That(() =>
                ApiEdge.StartAsync(services: services =>
                    services.AddSingleton(new ModuleDescriptor("hosts", [new OnlyTheseTypes(typeof(BrokenEndpoint))]))
                )
            )
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(nameof(BrokenEndpoint));
    }

    [Test]
    [Arguments(typeof(GuardedGlobalEndpoint), "[Public]")]
    [Arguments(typeof(TenantInGlobalEndpoint), "businessId")]
    [Arguments(typeof(KeyedGlobalEndpoint), "Idempotency-Key")]
    [Arguments(typeof(UnnamedGlobalEndpoint), "name of its resource")]
    [Arguments(typeof(BusinessesGlobalEndpoint), "'/businesses'")]
    [Arguments(typeof(FoundForAnyoneEndpoint), "[Self]")]
    [Arguments(typeof(FoundInABusinessEndpoint), "already names")]
    [Arguments(typeof(ForgottenKeyEndpoint), "ICurrentRequestKey")]
    [Arguments(typeof(FoundByNobodyEndpoint), "nobody registered it")]
    public async Task EndpointInATenantNobodyChecked_FailsTheStart(Type endpoint, string named)
    {
        var module = new ModuleDescriptor(
            "hosts",
            [
                new OnlyTheseTypes(
                    endpoint,
                    typeof(ReadEverythingHandler),
                    typeof(ReadGuardedHandler),
                    typeof(ReadOwnHandler)
                ),
            ]
        );

        var failure = await Assert
            .That(() =>
                ApiEdge.StartAsync(services: services =>
                    services
                        .AddSingleton(module)
                        .AddScoped<IQueryHandler<ReadEverything, Result<string>>, ReadEverythingHandler>()
                        .AddScoped<IQueryHandler<ReadGuarded, Result<string>>, ReadGuardedHandler>()
                        .AddScoped<IQueryHandler<ReadOwn, Result<string>>, ReadOwnHandler>()
                )
            )
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(endpoint.Name);
        await Assert.That(failure.Message).Contains(named);
    }

    [Test]
    public async Task EndpointOfABusiness_ThatAsksForNoPermission_FailsTheStart()
    {
        var module = new ModuleDescriptor(
            "hosts",
            [new OnlyTheseTypes(typeof(OwnInABusinessEndpoint), typeof(ReadOwnHandler))]
        );

        var failure = await Assert
            .That(() =>
                ApiEdge.StartAsync(services: services =>
                    services.AddSingleton(module).AddScoped<IQueryHandler<ReadOwn, Result<string>>, ReadOwnHandler>()
                )
            )
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains(nameof(OwnInABusinessEndpoint)).And.Contains("[Self]");
    }

    [Test]
    public async Task GlobalResource_WithSeveralRoutesInOneModule_Starts()
    {
        var module = new ModuleDescriptor(
            "hosts",
            [
                new OnlyTheseTypes(
                    typeof(EverythingEndpoint),
                    typeof(EverythingDetailsEndpoint),
                    typeof(ReadEverythingHandler)
                ),
            ]
        );

        await using var edge = await ApiEdge.StartAsync(services: services =>
            services
                .AddSingleton(module)
                .AddScoped<IQueryHandler<ReadEverything, Result<string>>, ReadEverythingHandler>()
        );

        var routes = edge
            .Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
            .Where(route =>
                (route.RoutePattern.RawText ?? string.Empty).StartsWith("/v1/everything", StringComparison.Ordinal)
            )
            .ToArray();
        await Assert
            .That(routes.Select(route => route.RoutePattern.RawText ?? string.Empty))
            .IsEquivalentTo(["/v1/everything", "/v1/everything/details"]);

        // Each of them says whose it is: the strict window of a caller is counted per module.
        await Assert
            .That(routes.Select(route => route.Metadata.GetMetadata<ModuleRoutes>()?.Module ?? string.Empty))
            .IsEquivalentTo(["hosts", "hosts"]);
    }

    [Test]
    public async Task GlobalResource_MappedByTwoModules_FailsTheStart()
    {
        var failure = await Assert
            .That(() =>
                ApiEdge.StartAsync(services: services =>
                    services
                        .AddSingleton(
                            new ModuleDescriptor(
                                "hosts",
                                [new OnlyTheseTypes(typeof(EverythingEndpoint), typeof(ReadEverythingHandler))]
                            )
                        )
                        .AddSingleton(
                            new ModuleDescriptor("other", [new OnlyTheseTypes(typeof(CasedEverythingEndpoint))])
                        )
                        .AddScoped<IQueryHandler<ReadEverything, Result<string>>, ReadEverythingHandler>()
                )
            )
            .Throws<InvalidOperationException>();

        await Assert.That(failure!.Message).Contains("'Everything'");
        await Assert.That(failure.Message).Contains("'hosts'");
    }
}
