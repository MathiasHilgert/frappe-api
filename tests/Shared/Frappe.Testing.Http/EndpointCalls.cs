using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Testing.Http;

/// <summary>
/// Sends a request to an endpoint by the name it is mapped under (<c>POST /orders/{orderId:guid}/close</c>), on an application that
/// was built but never started: the endpoint binds its parameters, resolves its handler from a scope of the application's services and
/// writes its answer, exactly as under a server. No middleware runs, so nothing here authenticates or authorizes the caller.
/// </summary>
public static class EndpointCalls
{
    /// <summary>Sends one request to <paramref name="endpoint"/> and returns what it answered.</summary>
    /// <param name="app">The application the module's endpoints were mapped on.</param>
    /// <param name="endpoint">The method and the route pattern as mapped: <c>GET /orders</c>.</param>
    /// <param name="route">The route values, as an object of one property each: <c>new { orderId }</c>.</param>
    /// <param name="query">The query string, with its question mark: <c>?ids=1</c>.</param>
    /// <param name="json">The JSON body.</param>
    public static async Task<HttpAnswer> SendAsync(
        this WebApplication app, string endpoint, object? route = null, string? query = null, string? json = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(endpoint);
        var mapped = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
            .SelectMany(candidate => (candidate.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [])
                .Select(method => (Name: $"{method} {candidate.RoutePattern.RawText}", Endpoint: candidate)))
            .ToArray();
        var found = mapped.Where(candidate => candidate.Name == endpoint).Select(candidate => candidate.Endpoint).SingleOrDefault()
            ?? throw new InvalidOperationException(
                $"No endpoint is mapped as '{endpoint}'. Mapped: {string.Join(", ", mapped.Select(candidate => candidate.Name))}.");

        await using var scope = app.Services.CreateAsyncScope();
        using var answer = new MemoryStream();
        using var body = new MemoryStream(Encoding.UTF8.GetBytes(json ?? string.Empty));
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider, Response = { Body = answer } };
        http.Request.Method = endpoint.Split(' ')[0];
        foreach (var (name, value) in new RouteValueDictionary(route))
        {
            http.Request.RouteValues[name] = Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        if (query is not null)
        {
            http.Request.QueryString = new QueryString(query);
        }

        if (json is not null)
        {
            http.Request.ContentType = "application/json";
            http.Request.ContentLength = body.Length;
            http.Request.Body = body;
            http.Features.Set<IHttpRequestBodyDetectionFeature>(new HasBody());
        }

        await found.RequestDelegate!(http);
        var location = http.Response.Headers.Location.ToString();
        return new HttpAnswer(http.Response.StatusCode, Encoding.UTF8.GetString(answer.ToArray()), location.Length == 0 ? null : location);
    }

    /// <summary>Says the request carries a body, as a server does for a request with a content length.</summary>
    private sealed class HasBody : IHttpRequestBodyDetectionFeature
    {
        public bool CanHaveBody => true;
    }
}
