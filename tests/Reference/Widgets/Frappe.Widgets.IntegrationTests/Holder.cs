using Npgsql;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>Somebody else, who holds something until they are disposed.</summary>
internal sealed class Holder : IAsyncDisposable
{
    private readonly NpgsqlConnection _connection;

    private Holder(string connectionString) => _connection = new(connectionString);

    public static async Task<Holder> HoldAsync(WidgetsApp app, string statement)
    {
        Holder holder = new(app.OwnerConnectionString);
        await holder._connection.OpenAsync();
        await holder._connection.BeginTransactionAsync();
#pragma warning disable CA2100 // Every caller writes the statement, with an id of its own at most.
        await using NpgsqlCommand hold = new(statement, holder._connection);
#pragma warning restore CA2100
        await hold.ExecuteNonQueryAsync();
        return holder;
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
