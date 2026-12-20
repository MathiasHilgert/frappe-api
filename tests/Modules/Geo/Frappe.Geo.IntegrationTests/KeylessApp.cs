namespace Frappe.Geo.IntegrationTests;

/// <summary>The module as it runs before anyone gives it a key of Google, and with the limit per origin of production.</summary>
public sealed class KeylessApp : GeoApp
{
    protected override string? GoogleKey => null;

    protected override int AddressRequestsPerMinute => 3;
}
