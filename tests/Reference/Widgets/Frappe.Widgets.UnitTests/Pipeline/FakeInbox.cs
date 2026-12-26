using Frappe.Platform.Triggers;

namespace Frappe.Widgets.UnitTests.Pipeline;

/// <summary>An in-memory inbox: a row recorded in a unit of work exists only once that unit of work commits.</summary>
internal sealed class FakeInbox : IInbox
{
    private readonly UnitOfWorkLog _log;
    private readonly List<InboxKey> _staged = [];

    public FakeInbox(UnitOfWorkLog log)
    {
        _log = log;
        log.Committed += () =>
        {
            Processed.UnionWith(_staged);
            _staged.Clear();
        };
        log.Discarded += _staged.Clear;
    }

    public HashSet<InboxKey> Processed { get; } = [];

    /// <summary>Makes the next record find the row already there, as when a concurrent delivery committed first.</summary>
    public bool ConcurrentDeliveryWins { get; set; }

    public ValueTask<bool> IsProcessedAsync(InboxKey key, CancellationToken cancellationToken) =>
        ValueTask.FromResult(Processed.Contains(key));

    public ValueTask<bool> RecordAsync(InboxKey key, CancellationToken cancellationToken)
    {
        _log.Entries.Add("inbox");
        if (ConcurrentDeliveryWins)
            return ValueTask.FromResult(false);

        _staged.Add(key);
        return ValueTask.FromResult(true);
    }

    public ValueTask RecordSeparatelyAsync(InboxKey key, CancellationToken cancellationToken)
    {
        _log.Entries.Add("inbox-separately");
        _log.OpenWhenAnotherConnectionWasAsked.Add(_log.Open);
        Processed.Add(key);
        return ValueTask.CompletedTask;
    }
}
