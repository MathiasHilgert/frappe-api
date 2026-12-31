using Frappe.Branches.Infrastructure;
using Frappe.Platform.Testing;
using TUnit.Core.Interfaces;

namespace Frappe.Branches.IntegrationTests;

/// <summary>The module on real PostgreSQL and NATS, started once per test session.</summary>
public class BranchesApp() : FrappeApp([new BranchesModule()]), IAsyncInitializer
{
    public Task InitializeAsync() => StartAsync();
}
