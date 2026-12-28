namespace Frappe.Platform.Testing;

/// <summary>Whoever is not a host: a browser that uploads a file, anybody who opens an address. It sends once, as it is told.</summary>
public static class Outside
{
    private static readonly HttpMessageInvoker Wire = new(new SocketsHttpHandler { AllowAutoRedirect = false });

    public static Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken = default
    ) => Wire.SendAsync(request, cancellationToken);

    public static async Task<HttpResponseMessage> GetAsync(Uri address, CancellationToken cancellationToken = default)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, address);
        return await SendAsync(request, cancellationToken);
    }
}
