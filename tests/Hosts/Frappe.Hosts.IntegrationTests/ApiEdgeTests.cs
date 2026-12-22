using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using Frappe.Hosting.Defaults;
using Frappe.Platform.Dependencies;
using Frappe.Platform.Testing;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>What the Api host does to every request before any module sees it.</summary>
public sealed class ApiEdgeTests
{
    private const string Origin = "https://app.example.com";

    [Test]
    public async Task UnknownRoute_IsAProblem_WithACodeAndTheTrace()
    {
        await using var api = await ApiEdge.StartAsync();

        using var response = await api.Client.GetAsync(Path("/nowhere"));

        using var problem = await ProblemAsync(response);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(problem.RootElement.GetProperty("type").GetString())
            .IsEqualTo("urn:frappe:error:platform.request.not_found");
        await Assert.That(problem.RootElement.GetProperty("code").GetString()).IsEqualTo("platform.request.not_found");
        await Assert.That(problem.RootElement.GetProperty("traceId").GetString()).IsNotEmpty();
        await Assert.That(problem.RootElement.GetProperty("detail").GetString()).IsNotEmpty();
    }

    [Test]
    [Arguments("/nowhere", HttpStatusCode.NotFound, "platform.request.not_found")]
    [Arguments("/boom", HttpStatusCode.InternalServerError, "platform.unexpected")]
    [Arguments("/conflict", HttpStatusCode.Conflict, "hosts.sample.not_open")]
    [Arguments("/gone", HttpStatusCode.Gone, "platform.request.invalid")]
    [Arguments("/leak", HttpStatusCode.InternalServerError, "platform.unexpected")]
    public async Task Problem_IsWhole_EvenForAClientThatTakesNoJson(string path, HttpStatusCode status, string code)
    {
        await using var api = await ApiEdge.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, Path(path));
        request.Headers.Add("Accept", "text/html");
        request.Headers.Add("Accept-Language", "es");

        using var response = await api.Client.SendAsync(request);

        // A client that asked for a page still learns what went wrong, in the one shape errors have.
        await Assert.That(response.StatusCode).IsEqualTo(status);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("application/problem+json");
        using var problem = await ProblemAsync(response);
        await Assert.That(problem.RootElement.GetProperty("code").GetString()).IsEqualTo(code);
        await Assert.That(problem.RootElement.GetProperty("traceId").GetString()).IsNotEmpty();
        await Assert.That(problem.RootElement.GetProperty("title").GetString()).IsNotEmpty();
        await Assert.That(problem.RootElement.GetProperty("detail").GetString()).IsNotEqualTo(ApiEdge.SecretDetail);
    }

    [Test]
    [Arguments("/gone", "Ya no está disponible")]
    [Arguments("/bad-gateway", "Error inesperado")]
    [Arguments("/unnamed", "Error inesperado")]
    public async Task Title_IsInTheLanguageOfTheRequest_EvenForAStatusThePlatformNeverAnswers(string path, string title)
    {
        await using var api = await ApiEdge.StartAsync();
        foreach (var accept in new[] { "text/html", "application/json" })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Path(path));
            request.Headers.Add("Accept", accept);
            request.Headers.Add("Accept-Language", "es");

            using var response = await api.Client.SendAsync(request);

            using var problem = await ProblemAsync(response);
            await Assert.That(problem.RootElement.GetProperty("title").GetString()).IsEqualTo(title);
        }
    }

    [Test]
    [Arguments("Production")]
    [Arguments("Development")]
    public async Task Exception_IsA500_WithATrace_AndNoInternalDetail(string environment)
    {
        await using var api = await ApiEdge.StartAsync(environment);

        using var response = await api.Client.GetAsync(Path("/boom"));

        var body = await response.Content.ReadAsStringAsync();
        using var problem = JsonDocument.Parse(body);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        await Assert.That(response.Content.Headers.ContentType!.MediaType).IsEqualTo("application/problem+json");
        await Assert.That(problem.RootElement.GetProperty("code").GetString()).IsEqualTo("platform.unexpected");
        await Assert.That(problem.RootElement.GetProperty("traceId").GetString()).IsNotEmpty();
        await Assert.That(problem.RootElement.GetProperty("detail").GetString()).Contains("traceId");
        await Assert.That(body).DoesNotContain(ApiEdge.SecretDetail);
        await Assert.That(body).DoesNotContain(nameof(InvalidOperationException));
    }

    [Test]
    public async Task ServerError_NeverCarriesDetail_EvenWhenAnEndpointWroteOne()
    {
        await using var api = await ApiEdge.StartAsync();

        using var response = await api.Client.GetAsync(Path("/leak"));

        var body = await response.Content.ReadAsStringAsync();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.InternalServerError);
        await Assert.That(body).Contains("platform.unexpected");
        await Assert.That(body).DoesNotContain(ApiEdge.SecretDetail);
    }

    [Test]
    public async Task ExpectedError_IsAProblem_WithTheStatusOfItsKind()
    {
        await using var api = await ApiEdge.StartAsync();

        using var response = await api.Client.GetAsync(Path("/conflict"));

        using var problem = await ProblemAsync(response);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        await Assert.That(problem.RootElement.GetProperty("code").GetString()).IsEqualTo("hosts.sample.not_open");
        await Assert.That(problem.RootElement.GetProperty("detail").GetString()).IsEqualTo("Sample 7 is not open.");
        await Assert.That(problem.RootElement.GetProperty("traceId").GetString()).IsNotEmpty();
    }

    [Test]
    [Arguments("/ok")]
    [Arguments("/nowhere")]
    [Arguments("/boom")]
    public async Task EveryResponse_CarriesTheSecurityHeaders(string path)
    {
        await using var api = await ApiEdge.StartAsync();

        using var response = await api.Client.GetAsync(Path(path));

        await Assert.That(response.Headers.GetValues("X-Content-Type-Options")).IsEquivalentTo(["nosniff"]);
        await Assert.That(response.Headers.GetValues("X-Frame-Options")).IsEquivalentTo(["DENY"]);
        await Assert.That(response.Headers.GetValues("Referrer-Policy")).IsEquivalentTo(["no-referrer"]);
        await Assert.That(response.Headers.Contains("Server")).IsFalse();
        await Assert.That(response.Headers.Contains("X-Powered-By")).IsFalse();
    }

    [Test]
    public async Task Server_RevealsNoTechnology_AndLimitsTheRequestBody()
    {
        await using var api = await ApiEdge.StartAsync(configure: settings =>
            settings["Api:MaxRequestBodyBytes"] = "2048"
        );

        var kestrel = api.Services.GetRequiredService<IOptions<KestrelServerOptions>>().Value;

        await Assert.That(kestrel.AddServerHeader).IsFalse();
        await Assert.That(kestrel.Limits.MaxRequestBodySize).IsEqualTo(2048);
    }

    [Test]
    public async Task OutsideDevelopment_HttpIsRedirectedToHttps_ButProbesAreAnswered()
    {
        await using var api = await ApiEdge.StartAsync(configure: settings => settings["HTTPS_PORT"] = "443");

        using var request = await api.Client.GetAsync(Path("/ok"));
        using var probe = await api.Client.GetAsync(Path(HealthPaths.Live));

        await Assert.That(request.StatusCode).IsEqualTo(HttpStatusCode.TemporaryRedirect);
        await Assert.That(request.Headers.Location).IsEqualTo(new Uri("https://api.example.com/ok"));
        await Assert.That(probe.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task OutsideDevelopment_HttpsResponsesCarryHsts()
    {
        await using var api = await ApiEdge.StartAsync(address: "https://api.example.com");

        using var response = await api.Client.GetAsync(Path("/ok"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.Headers.Contains("Strict-Transport-Security")).IsTrue();
    }

    [Test]
    public async Task InDevelopment_HttpIsServedAsIs()
    {
        await using var api = await ApiEdge.StartAsync("Development", configure: settings =>
            settings["HTTPS_PORT"] = "443"
        );

        using var response = await api.Client.GetAsync(Path("/ok"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Cors_AllowsOnlyTheListedOrigins()
    {
        await using var api = await ApiEdge.StartAsync(configure: settings =>
            settings["Api:AllowedOrigins:0"] = Origin
        );

        using var allowed = await FromOriginAsync(api, Origin);
        using var other = await FromOriginAsync(api, "https://evil.example.com");

        await Assert.That(allowed.Headers.GetValues("Access-Control-Allow-Origin")).IsEquivalentTo([Origin]);
        await Assert.That(other.Headers.Contains("Access-Control-Allow-Origin")).IsFalse();
    }

    [Test]
    public async Task Cors_LetsAListedOriginReadTheHeadersAClientActsOn()
    {
        await using var api = await ApiEdge.StartAsync(configure: settings =>
            settings["Api:AllowedOrigins:0"] = Origin
        );

        using var response = await FromOriginAsync(api, Origin);

        var exposed = response
            .Headers.GetValues("Access-Control-Expose-Headers")
            .SelectMany(value => value.Split(',', StringSplitOptions.TrimEntries));
        await Assert.That(exposed).IsEquivalentTo(["ETag", "Location", "Retry-After"]);
    }

    [Test]
    public async Task Cors_WithNoOriginConfigured_AllowsNone()
    {
        await using var api = await ApiEdge.StartAsync();

        using var response = await FromOriginAsync(api, Origin);

        await Assert.That(response.Headers.Contains("Access-Control-Allow-Origin")).IsFalse();
    }

    [Test]
    [Arguments("*")]
    [Arguments("https://*.example.com")]
    [Arguments("https://app.example.com/path")]
    [Arguments("app.example.com")]
    public async Task OriginThatIsNotExplicit_FailsTheStart(string origin)
    {
        var failure = await Assert
            .That(() => ApiEdge.StartAsync(configure: settings => settings["Api:AllowedOrigins:0"] = origin))
            .Throws<OptionsValidationException>();

        await Assert.That(failure!.Message).Contains("AllowedOrigins");
    }

    [Test]
    public async Task CallWhoseGatewayNamedItsPath_IsTracedByThatName_AndACallWithNoName_AsItWent()
    {
        await using var api = await ApiEdge.StartAsync();
        ConcurrentBag<Activity> calls = [];
        // It hears every call of the process, those of the tests at its side too: the path tells which are its own.
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => string.Equals(source.Name, "System.Net.Http", StringComparison.Ordinal),
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = calls.Add,
        };
        ActivitySource.AddActivityListener(listener);
        // A client of its own, with nothing that asks again: one call, one span.
        using var handler = new SocketsHttpHandler();
        using var client = new HttpMessageInvoker(handler);

        // Nobody listens there: the call fails, and it is traced all the same.
        using var named = new HttpRequestMessage(HttpMethod.Get, "http://127.0.0.1:1/traced/people/secret-person?of=x");
        named.RecordedAs("traced/people/{person}");
        using var plain = new HttpRequestMessage(HttpMethod.Get, "http://127.0.0.1:1/traced/open/thing");
        await Assert.That(() => client.SendAsync(named, CancellationToken.None)).Throws<HttpRequestException>();
        await Assert.That(() => client.SendAsync(plain, CancellationToken.None)).Throws<HttpRequestException>();

        string[] traced =
        [
            .. calls
                .Select(call => call.GetTagItem("url.full") as string ?? string.Empty)
                .Where(address => address.StartsWith("http://127.0.0.1:1/traced/", StringComparison.Ordinal))
                .Order(StringComparer.Ordinal),
        ];
        await Assert
            .That(traced)
            .IsEquivalentTo(["http://127.0.0.1:1/traced/open/thing", "http://127.0.0.1:1/traced/people/{person}"]);
        await Assert
            .That(calls.Select(call => call.GetTagItem("url.template") as string))
            .Contains("traced/people/{person}");
    }

    [Test]
    public async Task Request_IsTraced_WithoutWhatItsBrowserSaysOfItself()
    {
        await using var api = await ApiEdge.StartAsync();
        const string Browser = "Mozilla/5.0 (traced; one-of-a-kind)";
        ConcurrentBag<Activity> requests = [];
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => string.Equals(source.Name, "Microsoft.AspNetCore", StringComparison.Ordinal),
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = requests.Add,
        };
        ActivitySource.AddActivityListener(listener);

        // The path tells it from the requests of the tests at its side.
        using var request = new HttpRequestMessage(HttpMethod.Get, Path("/traced/browser"));
        request.Headers.UserAgent.ParseAdd(Browser);
        using var response = await api.Client.SendAsync(request);
        await FrappeApp.WaitUntilAsync(() => Task.FromResult(Traced().Any()), "the request is traced");

        await Assert
            .That(Traced().SelectMany(one => one.TagObjects).Select(tag => tag.Value?.ToString()))
            .DoesNotContain(Browser);

        IEnumerable<Activity> Traced() => requests.Where(one => one.GetTagItem("url.path") is "/traced/browser");
    }

    [Test]
    public async Task StrictWindow_IsOnePerModule_SoAModuleTakesNothingFromAnother()
    {
        await using var api = await ApiEdge.StartAsync(configure: settings =>
            settings["Api:StrictRateLimit:PermitLimit"] = "2"
        );

        using var first = await api.Client.GetAsync(Path("/kitchen/a"));
        using var second = await api.Client.GetAsync(Path("/kitchen/b"));
        using var third = await api.Client.GetAsync(Path("/kitchen/a"));
        using var other = await api.Client.GetAsync(Path("/orders/a"));

        // The strict routes of a module share its window, and the same caller is still served by another module.
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(third.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(other.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task StrictPolicy_RejectsTheCallerBeyondItsLimit_With429AndRetryAfter()
    {
        await using var api = await ApiEdge.StartAsync(configure: settings =>
            settings["Api:StrictRateLimit:PermitLimit"] = "2"
        );

        using var first = await api.Client.GetAsync(Path("/strict"));
        using var second = await api.Client.GetAsync(Path("/strict"));
        using var third = await api.Client.GetAsync(Path("/strict"));
        using var elsewhere = await api.Client.GetAsync(Path("/ok"));

        using var problem = await ProblemAsync(third);
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(third.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(third.Headers.RetryAfter!.Delta!.Value).IsGreaterThan(TimeSpan.Zero);
        await Assert
            .That(problem.RootElement.GetProperty("code").GetString())
            .IsEqualTo("platform.request.rate_limited");
        await Assert.That(problem.RootElement.GetProperty("detail").GetString()).Contains("Retry-After");

        // The strict window is its own: the same caller is still served everywhere else.
        await Assert.That(elsewhere.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task DefaultPolicy_LimitsEveryEndpointThatNamesNoOther_ButNeverTheProbes()
    {
        await using var api = await ApiEdge.StartAsync(configure: settings =>
            settings["Api:DefaultRateLimit:PermitLimit"] = "1"
        );

        using var first = await api.Client.GetAsync(Path("/ok"));
        using var second = await api.Client.GetAsync(Path("/ok"));
        using var probe = await api.Client.GetAsync(Path(HealthPaths.Live));

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(probe.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Liveness_NeverChecksADependency_AndReadinessSaysOnlyWhichOneIsDown()
    {
        await using var api = await ApiEdge.StartAsync();

        using var live = await api.Client.GetAsync(Path(HealthPaths.Live));
        using var ready = await api.Client.GetAsync(Path(HealthPaths.Ready));

        var body = await ready.Content.ReadAsStringAsync();
        await Assert.That(live.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(ready.StatusCode).IsEqualTo(HttpStatusCode.ServiceUnavailable);
        await Assert.That(body).Contains("\"postgresql\":\"critical dependency unavailable\"");
        await Assert.That(body).DoesNotContain("127.0.0.1");
        await Assert.That(body).DoesNotContain("hunter2");
    }

    private static Uri Path(string path) => new(path, UriKind.Relative);

    private static async Task<HttpResponseMessage> FromOriginAsync(ApiEdge api, string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Path("/ok"));
        request.Headers.Add("Origin", origin);
        return await api.Client.SendAsync(request);
    }

    private static async Task<JsonDocument> ProblemAsync(HttpResponseMessage response)
    {
        await Assert.That(response.Content.Headers.ContentType!.MediaType).IsEqualTo("application/problem+json");
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }
}
