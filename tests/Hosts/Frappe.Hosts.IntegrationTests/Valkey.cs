using Testcontainers.Redis;
using TUnit.Core.Interfaces;

namespace Frappe.Hosts.IntegrationTests;

/// <summary>The store two Api hosts share in a test.</summary>
public sealed class Valkey : IAsyncInitializer, IAsyncDisposable
{
    private readonly RedisContainer _container = new RedisBuilder("valkey/valkey:9.2.2").Build();

    public string ConnectionString => _container.GetConnectionString();

    public Task InitializeAsync() => _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
