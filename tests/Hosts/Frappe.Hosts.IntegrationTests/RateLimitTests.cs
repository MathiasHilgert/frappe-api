using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using Frappe.Platform.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// A caller has one window for the platform: it is told apart by the address a trusted proxy forwards, and counted
/// in the store every replica shares.
/// </summary>
[ClassDataSource<Valkey>(Shared = SharedType.PerClass)]
public sealed class RateLimitTests(Valkey valkey)
{
    private const string Proxy = "10.0.0.7";
    private static readonly DateTimeOffset Noon = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    [Test]
    [Arguments("10.0.0.7", "10.0.0.7")]
    [Arguments("10.0.0.0/8", "10.200.3.4")]
    [Arguments("fd00::/8", "fd12::1")]
    public async Task RequestThroughATrustedProxy_IsCountedByTheAddressItForwards(string trusted, string proxy)
    {
        await using var api = await StartAsync(limit: 1, trusted);
        var (caller, other) = (NewAddress(), NewAddress());

        using var first = await GetAsync(api, "/strict", proxy, forwarded: caller);
        using var again = await GetAsync(api, "/strict", proxy, forwarded: caller);
        using var another = await GetAsync(api, "/strict", proxy, forwarded: other);

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(another.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Arguments(null)]
    [Arguments(Proxy)]
    public async Task ForwardedAddress_FromAConnectionNobodyTrusts_IsIgnored(string? trusted)
    {
        await using var api = await StartAsync(limit: 1, trusted);

        var (caller, other, written) = (NewAddress(), NewAddress(), NewAddress());

        // The caller connects by itself and names a new address each time: it is still one caller.
        using var first = await GetAsync(api, "/strict", caller, forwarded: written);
        using var again = await GetAsync(api, "/strict", caller, forwarded: NewAddress());
        using var another = await GetAsync(api, "/strict", other, forwarded: written);

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(another.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task AddressTheCallerPutBeforeTheProxys_IsNotBelieved()
    {
        await using var api = await StartAsync(limit: 1, Proxy);

        var caller = NewAddress();

        // The proxy appends the address it saw; whatever the caller wrote before it changes nothing.
        using var first = await GetAsync(api, "/strict", Proxy, forwarded: $"{NewAddress()}, {caller}");
        using var again = await GetAsync(api, "/strict", Proxy, forwarded: $"{NewAddress()}, {caller}");

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
    }

    [Test]
    [Arguments(Proxy, "https")]
    [Arguments("198.51.100.7", "http")]
    public async Task SchemeTheProxyEnded_IsBelieved_OnlyFromATrustedOne(string connectsFrom, string scheme)
    {
        await using var api = await StartAsync(limit: 5, Proxy);
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/scheme", UriKind.Relative));
        request.Headers.Add(ConnectsFrom.Header, connectsFrom);
        request.Headers.Add("X-Forwarded-For", NewAddress());
        request.Headers.Add("X-Forwarded-Proto", "https");

        using var response = await api.Client.SendAsync(request);

        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo(scheme);
    }

    [Test]
    [Arguments("the-balancer")]
    [Arguments("10.0.0.300")]
    [Arguments("10.0.0.7/8")]
    [Arguments("10.0.0.0/40")]
    [Arguments("010.0.0.7")]
    [Arguments("10")]
    [Arguments("0.0.0.0/0")]
    [Arguments("::/0")]
    public async Task TrustedProxyNobodyCanRead_StopsTheStart_AndIsNamed(string proxy)
    {
        var start = async () =>
            await ApiEdge.StartAsync(configure: settings => settings["Api:TrustedProxies:0"] = proxy);

        var failure = await Assert.That(start).Throws<OptionsValidationException>();
        await Assert.That(failure!.Message).Contains(proxy).And.Contains("TrustedProxies");
    }

    [Test]
    public async Task TwoHostsOnTheSameStore_ReachTheLimitTogether()
    {
        await using var one = await StartAsync(limit: 3);
        await using var other = await StartAsync(limit: 3);
        var address = NewAddress();

        using var first = await GetAsync(one, "/strict", address);
        using var second = await GetAsync(other, "/strict", address);
        using var third = await GetAsync(one, "/strict", address);
        using var fourth = await GetAsync(other, "/strict", address);
        using var fifth = await GetAsync(one, "/strict", address);

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(third.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(fourth.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(fifth.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task StoreOutOfReach_EachHostCountsOnItsOwn_AndSaysSo()
    {
        using MetricRecorder alone = new("frappe.platform.rate_limit.fallbacks", everywhere: true);
        await using var one = await StartAsync(limit: 1, store: "127.0.0.1:1");
        await using var other = await StartAsync(limit: 1, store: "127.0.0.1:1");
        var address = NewAddress();

        using var first = await GetAsync(one, "/strict", address);
        using var again = await GetAsync(one, "/strict", address);
        using var elsewhere = await GetAsync(other, "/strict", address);

        // No request fails because of the store: the limit is each host's own until it answers.
        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(elsewhere.StatusCode).IsEqualTo(HttpStatusCode.OK);
        // Other tests of this run count too: every host with no store does.
        await Assert.That(alone.Measurements.Count).IsGreaterThanOrEqualTo(3);
    }

    [Test]
    public async Task CallerWithNoSession_HasOneWindow_WhateverBusinessItNames()
    {
        await using var api = await StartAsync(limit: 2);
        var address = NewAddress();

        using var first = await GetAsync(api, $"/tenants/{Guid.NewGuid()}/strict", address);
        using var second = await GetAsync(api, $"/tenants/{Guid.NewGuid()}/strict", address);
        using var third = await GetAsync(api, $"/tenants/{Guid.NewGuid()}/strict", address);

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(third.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
    }

    [Test]
    [Arguments("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", "2001:db8:1:3::1")]
    [Arguments("::ffff:192.0.2.1", "192.0.2.1", "192.0.2.2")]
    public async Task AddressesOfOneOrigin_ShareAWindow(string address, string sameOrigin, string another)
    {
        await using var api = await StartAsync(limit: 1);

        using var first = await GetAsync(api, "/strict", address);
        using var again = await GetAsync(api, "/strict", sameOrigin);
        using var other = await GetAsync(api, "/strict", another);

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(again.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(other.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task CallerWithASession_HasOneWindow_WhateverBusinessItNames_AndIsNotAnotherUser()
    {
        await using var api = await StartWithSessionsAsync(limit: 2);
        var address = NewAddress();
        var user = $"alice-{Guid.NewGuid():N}";

        using var first = await GetAsync(api, $"/tenants/{Guid.NewGuid()}/strict", address, user: user);
        using var second = await GetAsync(api, $"/tenants/{Guid.NewGuid()}/strict", address, user: user);
        using var third = await GetAsync(api, $"/tenants/{Guid.NewGuid()}/strict", address, user: user);
        using var someoneElse = await GetAsync(api, "/strict", address, user: $"bob-{Guid.NewGuid():N}");

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(third.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(someoneElse.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task CredentialNobodyAccepts_IsCountedByItsOrigin_AndThenRefused()
    {
        await using var api = await StartAsync(limit: 2);
        var (address, other) = (NewAddress(), NewAddress());

        // Production takes no Development session, so none of these is accepted.
        using var first = await GetAsync(api, "/strict", address, user: "one");
        using var second = await GetAsync(api, "/strict", address, user: "two");
        using var third = await GetAsync(api, "/strict", address, user: "three");
        using var elsewhere = await GetAsync(api, "/strict", other, user: "one");

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(third.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(elsewhere.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Refusal_SaysHowLongIsReallyLeft_AndWhoWaitsThatLongIsAnswered()
    {
        Clock clock = new(Noon.AddSeconds(40));
        await using var api = await StartAsync(limit: 2, clock: clock);
        var address = NewAddress();

        using var first = await GetAsync(api, "/strict", address);
        using var second = await GetAsync(api, "/strict", address);
        clock.Advance(TimeSpan.FromSeconds(5));
        using var refused = await GetAsync(api, "/strict", address);
        var wait = refused.Headers.RetryAfter!.Delta!.Value;
        clock.Advance(wait);
        using var afterTheWait = await GetAsync(api, "/strict", address);

        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(wait).IsEqualTo(TimeSpan.FromSeconds(56));
        await Assert.That(afterTheWait.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task OriginThatUsedItsBudgetOfTheDay_IsRefusedUntilTheDayEnds_WhileAnotherIsAnswered()
    {
        Clock clock = new(Noon);
        await using var api = await StartAsync(limit: 2, clock: clock, daily: 3);
        var (address, other) = (NewAddress(), NewAddress());

        using var first = await GetAsync(api, "/metered", address);
        using var second = await GetAsync(api, "/metered", address);
        clock.Advance(TimeSpan.FromHours(1));
        using var third = await GetAsync(api, "/metered", address);
        using var fourth = await GetAsync(api, "/metered", address);
        using var another = await GetAsync(api, "/metered", other);
        clock.Advance(TimeSpan.FromHours(11));
        using var tomorrow = await GetAsync(api, "/metered", address);

        await Assert.That(third.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(fourth.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(fourth.Headers.RetryAfter!.Delta!.Value).IsEqualTo(TimeSpan.FromHours(11));
        await Assert.That(another.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(tomorrow.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task OriginThatUsedItsBudgetOfTheDay_IsToldToWaitForTheDay_HoweverOftenItAsks()
    {
        Clock clock = new(Noon);
        await using var api = await StartAsync(limit: 3, clock: clock, daily: 2);
        var address = NewAddress();
        using var first = await GetAsync(api, "/metered", address);
        using var second = await GetAsync(api, "/metered", address);

        // What the day refuses takes nothing from the minute, so the wait never becomes the minute's.
        for (var refusal = 0; refusal < 4; refusal++)
        {
            using var refused = await GetAsync(api, "/metered", address);
            await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
            await Assert.That(refused.Headers.RetryAfter!.Delta!.Value).IsEqualTo(TimeSpan.FromHours(12));
        }
    }

    [Test]
    public async Task OriginThatUsedItsBudgetOfTheHour_WaitsLessThanAnHour_AndStillDoesEverythingElse()
    {
        Clock clock = new(Noon);
        await using var api = await StartAsync(limit: 2, clock: clock, hourly: 3);
        var address = NewAddress();

        using var first = await GetAsync(api, "/mail", address);
        using var second = await GetAsync(api, "/mail", address);
        clock.Advance(TimeSpan.FromMinutes(10));
        using var third = await GetAsync(api, "/mail", address);
        using var fourth = await GetAsync(api, "/mail", address);
        using var signIn = await GetAsync(api, "/strict", address);
        var wait = fourth.Headers.RetryAfter!.Delta!.Value;
        clock.Advance(wait);
        using var afterTheWait = await GetAsync(api, "/mail", address);

        await Assert.That(third.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(fourth.StatusCode).IsEqualTo(HttpStatusCode.TooManyRequests);
        await Assert.That(wait).IsLessThanOrEqualTo(TimeSpan.FromMinutes(51));
        await Assert.That(signIn.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(afterTheWait.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    private static string NewAddress()
    {
        var bytes = Guid.NewGuid().ToByteArray();
        bytes[0] = 0x20;
        bytes[1] = 0x01;
        return new IPAddress(bytes).ToString();
    }

    private static async Task<HttpResponseMessage> GetAsync(
        ApiEdge api,
        string path,
        string connectsFrom,
        string? forwarded = null,
        string? user = null
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.Add(ConnectsFrom.Header, connectsFrom);
        if (forwarded is not null)
            request.Headers.Add("X-Forwarded-For", forwarded);

        if (user is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Development", user);

        return await api.Client.SendAsync(request);
    }

    private Task<ApiEdge> StartWithSessionsAsync(int limit) =>
        StartAsync(limit, environment: "Development", configure: settings =>
            settings["Development:Authentication"] = "true"
        );

    private Task<ApiEdge> StartAsync(
        int limit,
        string? trusted = null,
        Clock? clock = null,
        int? hourly = null,
        int? daily = null,
        string? store = null,
        string environment = "Production",
        Action<Dictionary<string, string?>>? configure = null
    )
    {
        var isProduction = string.Equals(environment, "Production", StringComparison.Ordinal);
        return ApiEdge.StartAsync(
            environment,
            isProduction ? "http://api.example.com" : "http://localhost",
            settings =>
            {
                settings["Cache:ConnectionString"] = store ?? valkey.ConnectionString;
                foreach (var policy in (string[])["Strict", "Mail", "Metered"])
                    settings[$"Api:{policy}RateLimit:PermitLimit"] = limit.ToString(CultureInfo.InvariantCulture);

                settings["Api:MailRateLimit:HourlyPermitLimit"] = hourly?.ToString(CultureInfo.InvariantCulture);
                settings["Api:MeteredRateLimit:DailyPermitLimit"] = daily?.ToString(CultureInfo.InvariantCulture);
                settings["Api:TrustedProxies:0"] = trusted;
                configure?.Invoke(settings);
            },
            services =>
            {
                if (clock is not null)
                    services.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock));
            }
        );
    }
}
