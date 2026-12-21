using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace Frappe.Identity.IntegrationTests;

/// <summary>The service of leaked passwords, with one that is in a leak.</summary>
internal sealed class LeaksServer : HttpMessageHandler
{
    public const string Address = "https://leaks.test/";
    public const string Leaked = "contraseña filtrada";

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
#pragma warning disable CA5350 // It is the hash the real service lists its passwords by.
        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(Leaked)));
#pragma warning restore CA5350
        var isAsked = string.Equals(request.RequestUri!.Segments[^1], hash[..5], StringComparison.Ordinal);
        var content = new StringContent(isAsked ? $"{hash[5..]}:7" : string.Empty);
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content });
    }
}
