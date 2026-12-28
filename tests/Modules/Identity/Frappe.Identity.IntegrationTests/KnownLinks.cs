using System.Collections.Concurrent;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Identity.IntegrationTests;

/// <summary>Another module, that sent a link with a token to an address.</summary>
internal sealed class KnownLinks(ConcurrentDictionary<string, string> links) : IAddressProof
{
    public ValueTask<string?> FindAddressAsync(string token, CancellationToken cancellationToken) =>
        ValueTask.FromResult(links.GetValueOrDefault(token));
}
