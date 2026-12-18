namespace Frappe.Platform.Dependencies;

/// <summary>What a gateway says of a request it sends, for what the platform records of it.</summary>
public static class GatewayRequests
{
    private static readonly HttpRequestOptionsKey<string> Template = new("Frappe.Gateway.PathTemplate");

    /// <summary>
    /// Says that logs and traces name this request by the template of its path, such as <c>v1/places/{place}</c>,
    /// and never by the path itself. It is for a path that carries a value nobody should find in telemetry: an id
    /// that stands for a person, an address or a document. The request goes where it went.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="pathTemplate">The path with a name in braces where each such value is.</param>
    public static HttpRequestMessage RecordedAs(this HttpRequestMessage request, string pathTemplate)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(pathTemplate);
        request.Options.Set(Template, pathTemplate);
        return request;
    }

    /// <summary>The template a request is recorded by, when its gateway gave it one.</summary>
    public static string? PathTemplate(HttpRequestMessage request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Options.TryGetValue(Template, out var template) ? template : null;
    }

    /// <summary>
    /// Where a request went, as logs and traces say it: with no query, and with its template in place of its path
    /// when it has one.
    /// </summary>
    public static string RecordedAddress(HttpRequestMessage request)
    {
        var template = PathTemplate(request);
        var address = request.RequestUri;
        if (address is not { IsAbsoluteUri: true })
            return template ?? (address?.OriginalString.Split('?', '#')[0] ?? string.Empty);

        return template is null
            ? address.GetLeftPart(UriPartial.Path)
            : $"{address.GetLeftPart(UriPartial.Authority)}/{template.TrimStart('/')}";
    }
}
