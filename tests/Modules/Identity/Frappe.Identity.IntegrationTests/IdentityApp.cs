using Frappe.Identity.Infrastructure;
using Frappe.Platform.Testing;
using TUnit.Core.Interfaces;

namespace Frappe.Identity.IntegrationTests;

/// <summary>The module on real PostgreSQL and NATS, started once per test session.</summary>
public class IdentityApp() : FrappeApp([new IdentityModule()]), IAsyncInitializer
{
    public Task InitializeAsync() => StartAsync();
}
