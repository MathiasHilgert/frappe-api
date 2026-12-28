using System.Globalization;
using Microsoft.AspNetCore.Routing;

namespace Frappe.Platform.Http;

/// <summary>What a request that names no tenant says of the one its work belongs to.</summary>
/// <param name="Caller">The account of whoever is signed in.</param>
/// <param name="Key">The <c>Idempotency-Key</c>, for an endpoint that requires one.</param>
/// <param name="Route">The values of the route.</param>
public sealed record TenantClue(Guid Caller, string? Key, RouteValueDictionary Route)
{
    /// <summary>An id of the route, which its <c>:guid</c> constraint has already read.</summary>
    public Guid Id(string parameter) =>
        Guid.Parse(Convert.ToString(Route[parameter], CultureInfo.InvariantCulture)!, CultureInfo.InvariantCulture);
}
