using Microsoft.Extensions.Options;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// The connections of the auditor role. They are made when somebody first asks for one: a host that has no connection
/// string fails there, and says which setting it lacks.
/// </summary>
internal sealed class AuditorConnections(IOptions<AuditorOptions> options) : IAsyncDisposable
{
    private readonly Lazy<NpgsqlDataSource> _source = new(() =>
        NpgsqlDataSource.Create(options.Value.ConnectionString)
    );

    public ValueTask<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken) =>
        _source.Value.OpenConnectionAsync(cancellationToken);

    public ValueTask DisposeAsync() => _source.IsValueCreated ? _source.Value.DisposeAsync() : ValueTask.CompletedTask;
}
