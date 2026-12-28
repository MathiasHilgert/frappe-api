namespace Frappe.Platform.Testing;

/// <summary>Says what a request is part of, as any client that traces does, while a test records its statements.</summary>
internal sealed class TracedRequests(HttpMessageHandler server) : DelegatingHandler(server)
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        if (StatementRecorder.TraceParent is { } parent)
            request.Headers.TryAddWithoutValidation("traceparent", parent);

        return base.SendAsync(request, cancellationToken);
    }
}
