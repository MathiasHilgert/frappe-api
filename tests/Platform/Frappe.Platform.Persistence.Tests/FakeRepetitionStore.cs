using Frappe.Platform.Caching;
using Frappe.Platform.Persistence.Internal.Audit;

namespace Frappe.Platform.Persistence.Tests;

/// <summary>What counts and what remembers, in memory. It fails and forgets when a test says so.</summary>
internal sealed class FakeRepetitionStore : ISharedWindows, ISharedCounters, IAuditTallies
{
    /// <summary>How many are left in the window; none known when it does not answer.</summary>
    public int? Left { get; set; } = 0;

    public bool CountersAreDown { get; set; }

    /// <summary>It counts, and nobody hears how many.</summary>
    public bool AnswerIsLost { get; set; }

    public bool DatabaseIsDown { get; set; }

    /// <summary>The database answers, and takes no tally.</summary>
    public bool TalliesAreNotTaken { get; set; }

    /// <summary>Runs before a tally is written down.</summary>
    public Action? Opening { get; set; }

    public SharedWindow? Window { get; private set; }

    /// <summary>What each one asked to be counted by.</summary>
    public List<string> Names { get; } = [];

    public Dictionary<string, long> Counts { get; } = new(StringComparer.Ordinal);

    public List<AuditTally> Tallies { get; } = [];

    public ValueTask<WindowAnswer?> TakeAsync(
        string name,
        IReadOnlyList<SharedWindow> windows,
        CancellationToken cancellationToken
    )
    {
        Names.Add(name);
        Window = windows.Single();
        return ValueTask.FromResult<WindowAnswer?>(Left is null ? null : new(Left-- > 0, TimeSpan.Zero));
    }

    public ValueTask<long?> AddAsync(string id, TimeSpan lifetime, CancellationToken cancellationToken)
    {
        if (CountersAreDown)
            return ValueTask.FromResult<long?>(null);

        Counts[id] = Counts.GetValueOrDefault(id) + 1;
        return ValueTask.FromResult<long?>(AnswerIsLost ? null : Counts[id]);
    }

    public ValueTask<long?> ReadAsync(string id, CancellationToken cancellationToken) =>
        ValueTask.FromResult<long?>(CountersAreDown ? null : Counts.GetValueOrDefault(id));

    public ValueTask ForgetAsync(string id, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task RewriteAsync(AuditTally tally, string note, CancellationToken cancellationToken)
    {
        Tallies[Tallies.IndexOf(tally)] = tally with { Note = note };
        return Task.CompletedTask;
    }

    public Task<bool> IsOpenAsync(string id, CancellationToken cancellationToken) =>
        DatabaseIsDown
            ? throw new TimeoutException("The database does not answer.")
            : Task.FromResult(Tallies.Exists(one => string.Equals(one.Id, id, StringComparison.Ordinal)));

    public Task OpenAsync(AuditTally tally, CancellationToken cancellationToken)
    {
        Opening?.Invoke();
        if (DatabaseIsDown || TalliesAreNotTaken)
            throw new TimeoutException("The database does not answer.");

        if (!Tallies.Exists(one => string.Equals(one.Id, tally.Id, StringComparison.Ordinal)))
            Tallies.Add(tally);

        return Task.CompletedTask;
    }

    public Task DropAsync(string id, CancellationToken cancellationToken)
    {
        Tallies.RemoveAll(tally => string.Equals(tally.Id, id, StringComparison.Ordinal));
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<AuditTally>> ListDueAsync(
        DateTimeOffset now,
        AuditTally? after,
        int limit,
        CancellationToken cancellationToken
    ) => Task.FromResult<IReadOnlyList<AuditTally>>([.. Tallies.Where(tally => tally.DueAt <= now).Take(limit)]);

    public ValueTask<TimeSpan?> WaitAsync(
        string name,
        IReadOnlyList<SharedWindow> windows,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public ValueTask ForgetAsync(
        string name,
        IReadOnlyList<SharedWindow> windows,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();
}
