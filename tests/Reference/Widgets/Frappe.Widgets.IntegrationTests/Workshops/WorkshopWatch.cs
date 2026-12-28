using System.Collections.Concurrent;

namespace Frappe.Widgets.IntegrationTests.Workshops;

/// <summary>What the test says of each workshop, and what was asked and done for each person.</summary>
internal sealed class WorkshopWatch
{
    private readonly ConcurrentDictionary<Guid, Func<Result<Guid>>> _workshops = new();
    private readonly ConcurrentQueue<(Guid Caller, string? Key, int Widgets)> _asked = new();
    private readonly ConcurrentQueue<(string Caller, TenantId? Tenant, RequestKey Key)> _handled = new();
    private readonly ConcurrentDictionary<string, int> _failures = new(StringComparer.Ordinal);

    public void Set(Guid workshop, Func<Result<Guid>> answer) => _workshops[workshop] = answer;

    /// <summary>The next times the handler runs for this person, the connection is lost.</summary>
    public void LoseConnection(string caller, int times = 1) => _failures[caller] = times;

    public IReadOnlyList<(Guid Caller, string? Key, int Widgets)> AskedFor(string caller) =>
        [.. _asked.Where(one => one.Caller == Guid.Parse(caller))];

    public IReadOnlyList<(string Caller, TenantId? Tenant, RequestKey Key)> HandledFor(string caller) =>
        [.. _handled.Where(one => string.Equals(one.Caller, caller, StringComparison.Ordinal))];

    public Result<Guid> Find(Guid workshop, Guid caller, string? key, int widgets)
    {
        _asked.Enqueue((caller, key, widgets));
        return _workshops[workshop]();
    }

    public void Handled(string caller, TenantId? tenant, RequestKey key)
    {
        _handled.Enqueue((caller, tenant, key));
        if (_failures.TryGetValue(caller, out var left) && left > 0 && _failures.TryUpdate(caller, left - 1, left))
            throw new TimeoutException("The connection was lost.");
    }
}
