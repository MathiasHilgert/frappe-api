using System.Collections.Concurrent;
using Frappe.Platform.Application.Abstractions.Authorization;

namespace Frappe.Identity.IntegrationTests;

/// <summary>Another module, that sent a link with a token to an address. The token is the id of the link too.</summary>
internal sealed class KnownLinks(ConcurrentDictionary<string, string> links) : IAddressProof
{
    public ValueTask<ProvenAddress?> FindAddressAsync(string token, CancellationToken cancellationToken) =>
        ValueTask.FromResult(
            links.TryGetValue(token, out var address) ? new ProvenAddress(Guid.Parse(token), address) : null
        );
}
