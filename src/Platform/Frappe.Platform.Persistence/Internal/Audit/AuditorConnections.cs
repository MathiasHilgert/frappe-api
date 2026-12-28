using Microsoft.Extensions.Options;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// The connections of the auditor role. They are made when somebody first asks for one: a host that has no connection
/// string fails there, and says which setting it lacks. What an operator means is not for the owner of the database to say:
/// with a path of theirs, <c>=</c> could leave out what they do not want to be seen.
/// </summary>
internal sealed class AuditorConnections(IOptions<AuditorOptions> options) : IAsyncDisposable
{
    /// <summary>Its few jobs run one after another: the rest of the database is for the others.</summary>
    private const int Most = 5;

    private readonly Lazy<NpgsqlDataSource> _source = new(() =>
        NpgsqlDataSource.Create(
            new NpgsqlConnectionStringBuilder(options.Value.ConnectionString)
            {
                SearchPath = "pg_catalog, pg_temp",
                MaxPoolSize = Most,
            }
        )
    );

    public ValueTask<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken) =>
        _source.Value.OpenConnectionAsync(cancellationToken);

    public ValueTask DisposeAsync() => _source.IsValueCreated ? _source.Value.DisposeAsync() : ValueTask.CompletedTask;
}
