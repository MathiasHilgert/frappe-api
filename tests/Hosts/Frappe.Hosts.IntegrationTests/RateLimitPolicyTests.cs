using Frappe.Api;
using Frappe.Hosting.Defaults;
using Frappe.Platform.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>What the Api host ships with: which routes are limited apart from the rest, and for how long.</summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class RateLimitPolicyTests(HostsApp app)
{
    [Test]
    public async Task WhatSendsAMailToAnyAddress_IsLimitedApart()
    {
        await Assert
            .That(await RoutesOfAsync(RateLimitPolicies.Mail))
            .IsEquivalentTo([
                "v1/registrations",
                "v1/registrations/{registrationId:guid}/codes",
                "v1/password-resets",
                "v1/password-resets/{passwordResetId:guid}/codes",
                "v1/me/email-changes",
                "v1/me/email-changes/{emailChangeId:guid}/codes",
                "v1/businesses/{businessId:guid}/owner-invitations",
                "v1/businesses/{businessId:guid}/owner-invitations/{invitationId:guid}/links",
                "v1/businesses/{businessId:guid}/ownership-transfer",
                "v1/businesses/{businessId:guid}/closure",
                "v1/businesses/{businessId:guid}/reopening",
            ]);
    }

    [Test]
    public async Task WhatAsksAProviderThatBills_IsLimitedApart()
    {
        await Assert
            .That(await RoutesOfAsync(RateLimitPolicies.Metered))
            .IsEquivalentTo(["v1/countries/{code}/address-suggestions", "v1/countries/{code}/address-resolutions"]);
    }

    [Test]
    public async Task OnlyWhatCostsMoney_MayRefuseUntilTheDayEnds()
    {
        await using var api = new HostFactory<ApiHost>(app);

        var limits = api.Services.GetRequiredService<IOptions<ApiOptions>>().Value;

        await Assert.That(limits.MeteredRateLimit.DailyPermitLimit).IsEqualTo(100);
        await Assert.That(limits.StrictRateLimit.HourlyPermitLimit).IsEqualTo(100);
        await Assert.That(limits.MailRateLimit.HourlyPermitLimit).IsEqualTo(60);
        await Assert
            .That([limits.DefaultRateLimit, limits.StrictRateLimit, limits.MailRateLimit])
            .All(limit => limit.DailyPermitLimit is null);
    }

    private static string? PolicyOf(RouteEndpoint endpoint) =>
        endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;

    private async Task<string[]> RoutesOfAsync(string policy)
    {
        await using var api = new HostFactory<ApiHost>(app);
        return
        [
            .. api
                .Services.GetRequiredService<EndpointDataSource>()
                .Endpoints.OfType<RouteEndpoint>()
                .Where(endpoint => string.Equals(PolicyOf(endpoint), policy, StringComparison.Ordinal))
                .Select(endpoint => endpoint.RoutePattern.RawText!.TrimStart('/')),
        ];
    }
}
