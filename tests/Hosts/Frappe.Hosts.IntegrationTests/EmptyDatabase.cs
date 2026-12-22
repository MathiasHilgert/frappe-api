using Frappe.Platform.Testing;
using TUnit.Core.Interfaces;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>A database of its own, with no module: what the Migrator does in it is seen by no other test.</summary>
public sealed class EmptyDatabase() : FrappeApp([]), IAsyncInitializer
{
    protected override bool RunsMessaging => false;

    public Task InitializeAsync() => StartAsync();

    protected override void ConfigureSettings(IDictionary<string, string?> settings) => HostSettings.AddTo(settings);
}
