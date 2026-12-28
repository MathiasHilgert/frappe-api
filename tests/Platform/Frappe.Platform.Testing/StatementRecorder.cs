using System.Collections.Concurrent;
using System.Diagnostics;

namespace Frappe.Platform.Testing;

/// <summary>
/// What modules asked the database for the work a test does while this lives, over HTTP or through a client of the
/// fixture. The work of other tests is not in it, nor what a consumer does later with a message this work sent. The
/// session, the row-level security, the audit and the outbox are of the platform, which sends them in batches of its own:
/// they are not counted.
/// </summary>
public sealed class StatementRecorder : IDisposable
{
    private static readonly AsyncLocal<StatementRecorder?> Current = new();

    private readonly ConcurrentQueue<Statement> _statements = new();
    private readonly Activity _work = new Activity("work of a test").SetIdFormat(ActivityIdFormat.W3C).Start();

    public StatementRecorder()
    {
        Current.Value = this;
        ModuleCommands.Add(this);
    }

    public IReadOnlyList<Statement> Statements => [.. _statements];

    /// <summary>What a request says it is part of, so the server that answers it is found by it.</summary>
    internal static string? TraceParent => Current.Value?._work.Id;

    /// <summary>Forgets what was asked until now, such as what a test needed to arrange.</summary>
    public void Clear() => _statements.Clear();

    public void Dispose()
    {
        ModuleCommands.Remove(this);
        Current.Value = null;
        _work.Dispose();
    }

    internal void Record(Statement statement, Activity? asking)
    {
        if (IsOfThisWork(asking))
            _statements.Enqueue(statement);
    }

    private bool IsOfThisWork(Activity? asking)
    {
        while (asking is not null && !ReferenceEquals(asking, _work))
        {
            // A server only knows who called by its id. So does a consumer, which works after this and on its own.
            if (asking.Parent is null)
                return asking.Kind == ActivityKind.Server && asking.ParentSpanId == _work.SpanId;

            asking = asking.Parent;
        }

        return asking is not null;
    }
}
