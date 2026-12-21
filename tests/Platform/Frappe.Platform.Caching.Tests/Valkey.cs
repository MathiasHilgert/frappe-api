using Testcontainers.Redis;
using TUnit.Core.Interfaces;

namespace Frappe.Platform.Caching.Tests;

/// <summary>One Valkey for the tests that need a real one.</summary>
public sealed class Valkey : IAsyncInitializer, IAsyncDisposable
{
    private readonly RedisContainer _container = new RedisBuilder("valkey/valkey:9.2.2").Build();

    public string ConnectionString => _container.GetConnectionString();

    /// <summary>Stops answering and refuses nothing, as a store that hangs.</summary>
    public Task PauseAsync() => _container.PauseAsync();

    public Task UnpauseAsync() => _container.UnpauseAsync();

    public Task InitializeAsync() => _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
