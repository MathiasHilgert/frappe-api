using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using Frappe.Api;
using Frappe.Hosting.Defaults.Internal.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Constraints;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>
/// Whoever has to sign in first is told that and nothing else, whatever is wrong with what they sent.
/// </summary>
[ClassDataSource<HostsApp>(Shared = SharedType.PerTestSession)]
public sealed class NoSessionTests(HostsApp app)
{
    private const string Json = "application/json";

    /// <summary>
    /// What the framework or the platform refuses before an endpoint runs, each for a reason of its own.
    /// </summary>
    private static readonly (string Text, string? Type)[] Bodies =
    [
        (string.Empty, null),
        ("not json", Json),
        ("[]", Json),
        ("null", Json),
        ("{}", Json),
        ("""{ "nobodyReadsThis": 1 }""", Json),
        ("{}", "text/plain"),
        ("{}", "application/json; charset=nope"),
    ];

    /// <summary>
    /// It asks more than a thousand times. What is counted in the shared store is of every host here, and the others would
    /// be refused for it, so this one counts alone.
    /// </summary>
    private static readonly Dictionary<string, string?> NoLimit = new(StringComparer.Ordinal)
    {
        ["Cache:ConnectionString"] = "127.0.0.1:1",
        ["Api:DefaultRateLimit:PermitLimit"] = "100000",
        ["Api:StrictRateLimit:PermitLimit"] = "100000",
        ["Api:StrictRateLimit:HourlyPermitLimit"] = "100000",
        ["Api:MailRateLimit:PermitLimit"] = "100000",
        ["Api:MailRateLimit:HourlyPermitLimit"] = "100000",
        ["Api:MeteredRateLimit:PermitLimit"] = "100000",
        ["Api:MeteredRateLimit:HourlyPermitLimit"] = "100000",
        ["Api:MeteredRateLimit:DailyPermitLimit"] = "100000",
    };

    [Test]
    public async Task EveryRouteThatNeedsASession_Answers401_WhateverComesWithTheRequest()
    {
        await using var host = new HostFactory<ApiHost>(app, overrides: NoLimit);
        using var client = host.CreateClient();
        var routes = RoutesThatNeedASession(host.Services);
        List<string> wrong = [];

        foreach (var route in routes)
        {
            foreach (var (text, type) in Bodies)
            {
                using HttpRequestMessage request = new(new(MethodOf(route)), AddressOf(route));
                if (type is not null)
                {
                    request.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
                    request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(type);
                }

                using var response = await client.SendAsync(request);

                if (response.StatusCode != HttpStatusCode.Unauthorized)
                    wrong.Add(
                        $"{(int)response.StatusCode} {request.Method} {route.RoutePattern.RawText} {type} {text}"
                    );
            }
        }

        // The routes of the modules that ship, and not only those of the reference one.
        await Assert.That(routes.Length).IsGreaterThan(50);
        await Assert.That(wrong).IsEmpty();
    }

    private static RouteEndpoint[] RoutesThatNeedASession(IServiceProvider services) =>
        [
            .. services
                .GetRequiredService<EndpointDataSource>()
                .Endpoints.OfType<RouteEndpoint>()
                .Where(route =>
                    route.Metadata.GetMetadata<ModuleRoutes>() is not null
                    && EndpointPlan.For(route.Metadata.OfType<MethodInfo>().First(), services).Descriptor.Policy
                        is not { AdmitsAnyone: true }
                ),
        ];

    private static string MethodOf(RouteEndpoint route) =>
        route.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods.Single();

    /// <summary>
    /// The address of a route, with something no endpoint can read wherever the route lets it in, and the same in every
    /// parameter of its query.
    /// </summary>
    private static Uri AddressOf(RouteEndpoint route)
    {
        var path = string.Join(
            '/',
            route.RoutePattern.PathSegments.Select(segment => string.Concat(segment.Parts.Select(ValueOf)))
        );
        var query = route
            .Metadata.OfType<MethodInfo>()
            .First()
            .GetParameters()
            .SelectMany(parameter =>
                parameter.IsDefined(typeof(AsParametersAttribute))
                    ? parameter.ParameterType.GetProperties().Select(property => property.Name)
                    : [parameter.Name!]
            )
            .Select(name => $"{char.ToLowerInvariant(name[0])}{name[1..]}=what%20is%20this");
        return new($"/{path}?{string.Join('&', query)}", UriKind.Relative);

        string ValueOf(RoutePatternPart part) =>
            part switch
            {
                RoutePatternLiteralPart literal => literal.Content,
                RoutePatternSeparatorPart separator => separator.Content,
                RoutePatternParameterPart parameter => parameter.ParameterPolicies.Any(IsOfAnId)
                    ? Guid.CreateVersion7().ToString("D")
                    : "not-an-id",
                _ => throw new NotSupportedException($"What goes in {part}?"),
            };
    }

    private static bool IsOfAnId(RoutePatternParameterPolicyReference policy) =>
        policy.ParameterPolicy is GuidRouteConstraint
        || string.Equals(policy.Content, "guid", StringComparison.Ordinal);
}
