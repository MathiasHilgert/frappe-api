using System.Collections.Concurrent;
using System.Diagnostics;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Frappe.Platform.Testing;

/// <summary>
/// Every command that the DbContext of a module sends, in every fixture of the process. It listens before any context
/// exists, because EF Core remembers for a while that nobody did.
/// </summary>
internal sealed class ModuleCommands : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
{
    private static readonly string Executing = RelationalEventId.CommandExecuting.Name!;

    private static readonly ConcurrentDictionary<StatementRecorder, bool> Recorders = new();

    private static readonly Lazy<IDisposable> Listening = new(() =>
        DiagnosticListener.AllListeners.Subscribe(new ModuleCommands())
    );

    private ModuleCommands() { }

    /// <summary>Starts to listen, once for the process, and learns the modules a fixture loads.</summary>
    public static void Watch(IEnumerable<string> modules)
    {
        SchemaBoundary.Learn(modules);
        _ = Listening.Value;
    }

    public static void Add(StatementRecorder recorder) => Recorders.TryAdd(recorder, value: true);

    public static void Remove(StatementRecorder recorder) => Recorders.TryRemove(recorder, out _);

    void IObserver<DiagnosticListener>.OnNext(DiagnosticListener value)
    {
        if (string.Equals(value.Name, DbLoggerCategory.Name, StringComparison.Ordinal))
            value.Subscribe(this, name => string.Equals(name, Executing, StringComparison.Ordinal));
    }

    void IObserver<KeyValuePair<string, object?>>.OnNext(KeyValuePair<string, object?> value)
    {
        if (value.Value is not CommandEventData { Context: ModuleDbContext context } sent)
            return;

        var text = sent.Command.CommandText;
        SchemaBoundary.Check(context.Schema, text);
        if (Recorders.IsEmpty)
            return;

        var parameters = sent.Command.Parameters.Cast<NpgsqlParameter>().Select(parameter => parameter.Clone());
        Statement statement = new(context.Schema, text, [.. parameters]);
        foreach (var recorder in Recorders.Keys)
            recorder.Record(statement, Activity.Current);
    }

    void IObserver<DiagnosticListener>.OnCompleted() { }

    void IObserver<DiagnosticListener>.OnError(Exception error) { }

    void IObserver<KeyValuePair<string, object?>>.OnCompleted() { }

    void IObserver<KeyValuePair<string, object?>>.OnError(Exception error) { }
}
