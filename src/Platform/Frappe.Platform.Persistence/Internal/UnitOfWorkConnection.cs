using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>
/// The connection of one dependency injection scope. Every module DbContext of the scope uses it, so a unit of
/// work is one transaction on one connection whatever the number of contexts a handler touches.
/// </summary>
internal sealed class UnitOfWorkConnection(NpgsqlDataSource dataSource) : IAsyncDisposable
{
    private readonly List<ModuleDbContext> _contexts = [];

    public NpgsqlConnection Connection { get; } = dataSource.CreateConnection();

    public NpgsqlTransaction? Transaction { get; private set; }

    public IReadOnlyList<ModuleDbContext> Contexts => _contexts;

    /// <summary>Called when the scope creates a module DbContext: it joins the open transaction, if there is one.</summary>
    public void Enlist(ModuleDbContext context)
    {
        _contexts.Add(context);
        if (Transaction is not null)
            context.Database.UseTransaction(Transaction);
    }

    public async ValueTask<NpgsqlTransaction> BeginAsync(CancellationToken cancellationToken)
    {
        if (Transaction is not null)
            throw new InvalidOperationException("A unit of work is already open in this scope.");

        if (Connection.State != System.Data.ConnectionState.Open)
            await Connection.OpenAsync(cancellationToken);

        Transaction = await Connection.BeginTransactionAsync(cancellationToken);
        foreach (var context in _contexts)
            await context.Database.UseTransactionAsync(Transaction, cancellationToken);

        return Transaction;
    }

    /// <summary>
    /// Ends the transaction and returns the connection to the pool. What was read in it is forgotten: a handler with an
    /// external effect opens its next unit of work in this same scope, and would otherwise be given the copy it had,
    /// whatever the database holds by then.
    /// </summary>
    public async ValueTask EndAsync()
    {
        foreach (var context in _contexts)
        {
            await context.Database.UseTransactionAsync(transaction: null);
            context.ChangeTracker.Clear();
        }

        if (Transaction is not null)
            await Transaction.DisposeAsync();

        Transaction = null;
        await Connection.CloseAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (Transaction is not null)
            await Transaction.DisposeAsync();

        await Connection.DisposeAsync();
    }
}
