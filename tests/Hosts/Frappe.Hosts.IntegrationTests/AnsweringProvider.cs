using System.Net;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A provider that answers everything, so that no host under test reaches for the network.</summary>
internal sealed class AnsweringProvider : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    ) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
}
