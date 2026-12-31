using System.Diagnostics;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal.Audit;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>
/// Opens the transaction of a unit of work and sets its tenant with a transaction-local setting, which is what
/// the row-level security policies read. The setting ends with the transaction, so pooled connections are safe.
/// </summary>
internal sealed class EfUnitOfWorkFactory(
    ConstraintErrorMap constraints,
    OutboxComposer outbox,
    AuditWriter audit,
    TimeProvider time
) : IUnitOfWorkFactory
{
    public async ValueTask<IUnitOfWorkSession> BeginAsync(
        IServiceProvider scope,
        UnitOfWorkOptions options,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(scope);
        var connection = scope.GetRequiredService<UnitOfWorkConnection>();
        var transaction = await connection.BeginAsync(cancellationToken);
        try
        {
            await using var batch = new NpgsqlBatch(connection.Connection, transaction);
            // What a query reads in several statements is of one moment: nobody deletes in between what the next one
            // looks for. Since it writes nothing, it never has to be tried again.
            if (options.ReadOnly)
                batch.BatchCommands.Add(new("SET TRANSACTION ISOLATION LEVEL REPEATABLE READ, READ ONLY"));

            if (options.Tenant is { } tenant)
            {
                var setTenant = new NpgsqlBatchCommand("SELECT set_config('app.tenant_id', $1, true)");
                setTenant.Parameters.Add(new NpgsqlParameter { Value = tenant.Value.ToString("D") });
                batch.BatchCommands.Add(setTenant);
            }

            if (batch.BatchCommands.Count > 0)
                await batch.ExecuteNonQueryAsync(cancellationToken);
        }
        catch
        {
            await connection.EndAsync();
            throw;
        }

        return new Session(connection, constraints, outbox, audit, time, scope, options.Tenant);
    }

    private sealed class Session(
        UnitOfWorkConnection connection,
        ConstraintErrorMap constraints,
        OutboxComposer outbox,
        AuditWriter audit,
        TimeProvider time,
        IServiceProvider scope,
        TenantId? tenant
    ) : IUnitOfWorkSession
    {
        private readonly List<Action> _counters = [];
        private bool _ended;

        public ValueTask<Error?> FlushAsync(CancellationToken cancellationToken) =>
            FlushAsync(isPart: false, cancellationToken);

        public async ValueTask<T> RunPartAsync<T>(
            Func<CancellationToken, ValueTask<T>> work,
            CancellationToken cancellationToken
        )
            where T : IOutcome<T>
        {
            ArgumentNullException.ThrowIfNull(work);
            if (connection.Contexts.Any(context => context.ChangeTracker.HasChanges()))
                throw new InvalidOperationException(
                    "Something was changed already: what is written first goes before it."
                );

            HashSet<object> readBefore = new(
                Entries().Select(entry => entry.Entity),
                ReferenceEqualityComparer.Instance
            );
            var result = await work(cancellationToken);
            if (result.IsFailure)
                return result;

            if (await FlushAsync(isPart: true, cancellationToken) is { } error)
                return T.Failure(error);

            foreach (var entry in Entries().Where(entry => !readBefore.Contains(entry.Entity)).ToList())
                entry.State = EntityState.Detached;

            return result;
        }

        public async ValueTask<Error?> CommitAsync(CancellationToken cancellationToken)
        {
            try
            {
                await connection.Transaction!.CommitAsync(cancellationToken);
            }
            catch (PostgresException exception) when (constraints.Find(exception.ConstraintName) is { } error)
            {
                // A deferred constraint is checked at commit.
                return error;
            }

            _ended = true;
            await connection.EndAsync();
            _counters.ForEach(count => count());
            return null;
        }

        public async ValueTask RollbackAsync(CancellationToken cancellationToken)
        {
            if (_ended)
                return;

            _ended = true;
            // A handler with an external effect opens its next unit of work in this same scope.
            scope.GetRequiredService<PendingMessages>().Clear();
            scope.GetRequiredService<AuditTrail>().Take();
            try
            {
                await connection.Transaction!.RollbackAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is NpgsqlException or IOException or InvalidOperationException)
            {
                // The connection is gone, and with it the transaction. Throwing here would replace the failure
                // that caused the rollback, which is the one the retry strategy has to see.
            }
            finally
            {
                await connection.EndAsync();
            }
        }

        public ValueTask DisposeAsync() => RollbackAsync(CancellationToken.None);

        /// <summary>
        /// Writes what was changed. The audit has one entry for the whole unit of work, so what a part changed waits
        /// for it.
        /// </summary>
        private async ValueTask<Error?> FlushAsync(bool isPart, CancellationToken cancellationToken)
        {
            // The entities are compared once, here. Every read of a change tracker below would compare all of them
            // again, and nothing changes them from now on.
            using var compared = new ComparedOnce(connection.Contexts);

            // Before the save, which makes the change tracker forget a deleted aggregate and what it raised.
            var deleted = OutboxComposer.Deleted(connection.Contexts);
            foreach (var context in connection.Contexts)
            {
                try
                {
#pragma warning disable RS0030 // The unit of work is the one place that saves.
                    await context.SaveChangesAsync(cancellationToken);
#pragma warning restore RS0030
                }
                catch (VersionMismatchException)
                {
                    return PlatformErrors.VersionMismatch;
                }
                catch (DbUpdateConcurrencyException exception) when (!PostgresRetryStrategy.IsTransient(exception))
                {
                    // The provider says the same of a deadlock, in which nobody changed what was read: that one is run
                    // again.
                    return PersistenceErrors.ConcurrencyConflict;
                }
                catch (DbUpdateException exception) when (Translate(exception) is { } error)
                {
                    return error;
                }
            }

            // After the save, so every aggregate that stays already carries the version that will commit.
            var entries = outbox.Compose(scope, connection.Contexts, deleted, tenant);
            await WriteAsync(entries, isPart, cancellationToken);
            foreach (
                var aggregate in connection
                    .Contexts.SelectMany(context => context.ChangeTracker.Entries<IAggregateRoot>())
                    .Concat(deleted)
            )
            {
                _counters.AddRange(aggregate.Entity.DomainEvents.Select(DomainEventMetrics.CounterOf).OfType<Action>());
                aggregate.Entity.ClearDomainEvents();
            }

            scope.GetRequiredService<PendingMessages>().Clear();
            return null;
        }

        private IEnumerable<EntityEntry> Entries() =>
            connection.Contexts.SelectMany(context => context.ChangeTracker.Entries());

        /// <summary>The messages and the entry of the audit leave together, in one round trip.</summary>
        private async ValueTask WriteAsync(List<OutboxEntry> messages, bool isPart, CancellationToken cancellationToken)
        {
            var started = time.GetTimestamp();
            var entry = isPart ? null : audit.Compose(scope, tenant);
            if (entry is null && messages.Count == 0)
                return;

            await using var batch = new NpgsqlBatch(connection.Connection, connection.Transaction);
            OutboxWriter.Add(batch, messages);
            if (entry is not null)
                audit.Add(batch, entry);

            await batch.ExecuteNonQueryAsync(cancellationToken);
            if (entry is null)
                return;

            Activity.Current?.SetTag(AuditTelemetry.EntryTag, entry.Id.ToString("D"));
            var duration = time.GetElapsedTime(started);
            _counters.Add(() => AuditTelemetry.Written(entry.Module, entry.Kind, entry.Result, duration, entry.Bytes));
        }

        private Error? Translate(DbUpdateException exception) =>
            exception.InnerException is PostgresException postgres ? constraints.Find(postgres.ConstraintName) : null;
    }
}
