using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Triggers;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>Records what happened to every unit of work, and lets a test make the flush or the commit fail.</summary>
internal sealed class UnitOfWorkLog : IUnitOfWorkFactory
{
    public List<string> Entries { get; } = [];

    public List<UnitOfWorkOptions> Opened { get; } = [];

    public Error? FlushError { get; set; }

    /// <summary>What a commit answers instead of committing.</summary>
    public Error? CommitError { get; set; }

    public int CommitFailures { get; set; }

    /// <summary>How many units of work hold a connection now.</summary>
    public int Open { get; private set; }

    /// <summary>How many were open each time something asked for a connection of its own.</summary>
    public List<int> OpenWhenAnotherConnectionWasAsked { get; } = [];

    /// <summary>Runs when a unit of work commits, so other fakes commit what they staged in it.</summary>
    public Action? Committed { get; set; }

    /// <summary>Runs when a unit of work opens or rolls back, so other fakes drop what an abandoned one staged.</summary>
    public Action? Discarded { get; set; }

    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "The session is returned to the pipeline, which disposes it."
    )]
    public ValueTask<IUnitOfWorkSession> BeginAsync(
        IServiceProvider scope,
        UnitOfWorkOptions options,
        CancellationToken cancellationToken
    )
    {
        Opened.Add(options);
        Entries.Add("begin");
        Open++;
        Discarded?.Invoke();
        return ValueTask.FromResult<IUnitOfWorkSession>(new Session(this, scope));
    }

    private sealed class Session(UnitOfWorkLog log, IServiceProvider scope) : IUnitOfWorkSession
    {
        private bool _isOver;

        public ValueTask<Error?> FlushAsync(CancellationToken cancellationToken)
        {
            log.Entries.Add("flush");
            return ValueTask.FromResult(log.FlushError);
        }

        public async ValueTask<T> RunPartAsync<T>(
            Func<CancellationToken, ValueTask<T>> work,
            CancellationToken cancellationToken
        )
            where T : IOutcome<T>
        {
            log.Entries.Add("part");
            return await work(cancellationToken);
        }

        public ValueTask<Error?> CommitAsync(CancellationToken cancellationToken)
        {
            if (log.CommitFailures > 0)
            {
                log.CommitFailures--;
                throw new TransientFailureException();
            }

            if (log.CommitError is { } error)
                return ValueTask.FromResult<Error?>(error);

            log.Entries.Add("commit");
            GiveBackConnection();
            log.Committed?.Invoke();
            ((FakeWidgetRepository)scope.GetService(typeof(FakeWidgetRepository))!).Commit();
            return ValueTask.FromResult<Error?>(null);
        }

        public ValueTask RollbackAsync(CancellationToken cancellationToken)
        {
            // As PostgreSQL's driver does with a caller who is no longer there.
            cancellationToken.ThrowIfCancellationRequested();
            log.Entries.Add("rollback");
            GiveBackConnection();
            log.Discarded?.Invoke();
            return ValueTask.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            GiveBackConnection();
            return ValueTask.CompletedTask;
        }

        private void GiveBackConnection()
        {
            if (_isOver)
                return;

            _isOver = true;
            log.Open--;
        }
    }
}
