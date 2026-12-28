using Frappe.Businesses.Infrastructure;
using Frappe.Platform.Testing;
using TUnit.Core.Interfaces;

namespace Frappe.Businesses.IntegrationTests;

/// <summary>The module on real PostgreSQL and NATS, started once per test session.</summary>
public class BusinessesApp() : FrappeApp([new BusinessesModule()]), IAsyncInitializer
{
    public Task InitializeAsync() => StartAsync();
}
