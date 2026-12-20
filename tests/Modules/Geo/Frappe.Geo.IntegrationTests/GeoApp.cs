using Frappe.Geo.Infrastructure;
using TUnit.Core.Interfaces;

namespace Frappe.Geo.IntegrationTests;

/// <summary>The module on real PostgreSQL and NATS, started once per test session.</summary>
public class GeoApp() : FrappeApp([new GeoModule()]), IAsyncInitializer
{
    public Task InitializeAsync() => StartAsync();
}
