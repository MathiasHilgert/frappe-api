using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Messaging;
using Frappe.Platform.Triggers;

namespace Frappe.Platform.Scheduling.Tests;

/// <summary>Everything a tick reaches, in memory.</summary>
internal sealed class FakeWorld(int tenants)
    : IJobLock,
        ITenantDirectory,
        IOutboxStore,
        ITriggerPipeline,
        IAsyncDisposable
{
    private readonly List<TenantId> _tenants =
    [
        .. Enumerable.Range(0, tenants).Select(_ => new TenantId(Guid.CreateVersion7())).OrderBy(id => id.Value),
    ];

    /// <summary>A tenant that is kept and does not work, after every other one.</summary>
    public TenantId Closed { get; } = new(Guid.AllBitsSet);

    public List<IReadOnlyList<OutboxMessage>> Appended { get; } = [];

    public bool IsLocked { get; init; }

    public bool Breaks { get; init; }

    public int Released { get; private set; }

    public ValueTask<IAsyncDisposable?> TryAcquireAsync(string job, CancellationToken cancellationToken) =>
        ValueTask.FromResult<IAsyncDisposable?>(IsLocked ? null : this);

    public Task<IReadOnlyList<TenantId>> ListActiveAsync(
        TenantId? after,
        int limit,
        CancellationToken cancellationToken
    ) =>
        Task.FromResult<IReadOnlyList<TenantId>>([
            .. _tenants.Where(id => after is not { } last || id.Value > last.Value).Take(limit),
        ]);

    public Task<IReadOnlyList<TenantId>> ListKeptAsync(
        TenantId? after,
        int limit,
        CancellationToken cancellationToken
    ) =>
        Task.FromResult<IReadOnlyList<TenantId>>([
            .. _tenants.Append(Closed).Where(id => after is not { } last || id.Value > last.Value).Take(limit),
        ]);

    public Task<bool> ExistsAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        Task.FromResult(_tenants.Contains(tenantId));

    public Task<bool> IsActiveAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        ExistsAsync(tenantId, cancellationToken);

    public ValueTask AppendAsync(
        string moduleName,
        IReadOnlyList<OutboxMessage> messages,
        CancellationToken cancellationToken
    )
    {
        if (Breaks)
            throw new InvalidOperationException("The database is down.");

        Appended.Add(messages);
        return ValueTask.CompletedTask;
    }

    public ValueTask<OutboxClaim> ClaimAsync(
        string moduleName,
        int batchSize,
        TimeSpan lease,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public ValueTask SettleAsync(
        string moduleName,
        OutboxClaim claim,
        IReadOnlyCollection<OutboxReceipt> receipts,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public ValueTask<OutboxBacklog> BacklogAsync(string moduleName, CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public ValueTask<TriggerOutcome<T>> RunAsync<T>(
        TriggerInvocation invocation,
        Func<TriggerScope, CancellationToken, ValueTask<T>> body,
        Func<T, TriggerVerdict> verdict,
        CancellationToken cancellationToken
    ) => throw new NotSupportedException();

    public ValueTask DisposeAsync()
    {
        Released++;
        return ValueTask.CompletedTask;
    }
}
