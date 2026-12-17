using Frappe.Platform.Http;

namespace Frappe.Platform.Testing;

public static class HttpClientExtensions
{
    /// <summary>
    /// Posts with an <c>Idempotency-Key</c> of its own, which every endpoint that creates something requires.
    /// </summary>
    public static async Task<HttpResponseMessage> PostOnceAsync(
        this HttpClient client,
        string path,
        object? body = null,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(client);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(path, UriKind.Relative));
        request.Headers.Add(IdempotencyMetadata.Header, Guid.CreateVersion7().ToString("D"));
        if (body is not null)
            request.Content = JsonContent.Create(body, body.GetType());

        return await client.SendAsync(request, cancellationToken);
    }
}
