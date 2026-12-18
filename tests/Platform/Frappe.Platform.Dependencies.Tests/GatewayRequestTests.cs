using System.Net;
using Frappe.Platform.Dependencies.Internal;
using Microsoft.Extensions.Logging;
using TUnit.Assertions.Enums;

namespace Frappe.Platform.Dependencies.Tests;

public sealed class GatewayRequestTests
{
    private const string Secret = "secret-person";

    [Test]
    [Arguments(
        "https://api.test/v1/people/secret-person?of=x#part",
        "v1/people/{person}",
        "https://api.test/v1/people/{person}"
    )]
    [Arguments(
        "https://api.test:8443/v1/people/secret-person",
        "/v1/people/{person}",
        "https://api.test:8443/v1/people/{person}"
    )]
    [Arguments("https://api.test/v1/open/thing?of=x#part", null, "https://api.test/v1/open/thing")]
    [Arguments("v1/people/secret-person?of=x", "v1/people/{person}", "v1/people/{person}")]
    [Arguments("v1/open/thing?of=x#part", null, "v1/open/thing")]
    public async Task Request_IsRecordedWithNoQuery_AndByItsTemplateWhenItsGatewayGaveOne(
        string address,
        string? template,
        string recorded
    )
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, UriKind.RelativeOrAbsolute));
        if (template is not null)
            request.RecordedAs(template);

        await Assert.That(GatewayRequests.RecordedAddress(request)).IsEqualTo(recorded);
        await Assert.That(GatewayRequests.PathTemplate(request)).IsEqualTo(template);
    }

    [Test]
    public async Task RequestWithNoAddress_IsRecordedAsNothing_AndATemplateIsNeverBlank()
    {
        using var request = new HttpRequestMessage();

        await Assert.That(GatewayRequests.RecordedAddress(request)).IsEqualTo(string.Empty);
        await Assert.That(() => request.RecordedAs(" ")).Throws<ArgumentException>();
        await Assert.That(() => GatewayRequests.RecordedAs(null!, "v1/x")).Throws<ArgumentNullException>();
        await Assert.That(() => GatewayRequests.PathTemplate(null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task CallOfAGateway_IsLoggedByTheTemplateOfItsPath_WhateverBecomesOfIt()
    {
        var heard = new HeardLogger<GatewayClientLogger>();
        var logger = new GatewayClientLogger(heard);
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.test/v1/people/{Secret}?of=x");
        request.RecordedAs("v1/people/{person}");
        using var response = new HttpResponseMessage(HttpStatusCode.Accepted);

        var context = logger.LogRequestStart(request);
        logger.LogRequestStop(context, request, response, TimeSpan.FromMilliseconds(12));
        logger.LogRequestFailed(
            context,
            request,
            response: null,
            new HttpRequestException($"Could not reach https://api.test/v1/people/{Secret}."),
            TimeSpan.FromMilliseconds(34)
        );

        await Assert
            .That(heard.Heard)
            .IsEquivalentTo(
                [
                    (LogLevel.Information, "Sending HTTP request GET https://api.test/v1/people/{person}"),
                    (
                        LogLevel.Information,
                        "Received HTTP response 202 of GET https://api.test/v1/people/{person} after 12ms"
                    ),
                    (
                        LogLevel.Warning,
                        "HTTP request GET https://api.test/v1/people/{person} failed with HttpRequestException after 34ms"
                    ),
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    [Arguments(LogLevel.Warning, 1)]
    [Arguments(LogLevel.Error, 0)]
    public async Task CallOfAGateway_IsNotLogged_BelowTheLevelThatIsOn(LogLevel lowest, int heardCount)
    {
        var heard = new HeardLogger<GatewayClientLogger> { Lowest = lowest };
        var logger = new GatewayClientLogger(heard);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.test/v1/open/thing");
        using var response = new HttpResponseMessage(HttpStatusCode.OK);

        logger.LogRequestStart(request);
        logger.LogRequestStop(null, request, response, TimeSpan.Zero);
        logger.LogRequestFailed(null, request, null, new TimeoutException(), TimeSpan.Zero);

        await Assert.That(heard.Heard.Count).IsEqualTo(heardCount);
    }
}
