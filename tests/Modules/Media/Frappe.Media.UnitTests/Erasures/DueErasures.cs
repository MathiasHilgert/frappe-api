using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Media.UnitTests.Erasures;

/// <summary>The erasures that are due, in memory, and the ones that were answered.</summary>
internal sealed class DueErasures(params TenantId[] due) : ITenantErasures
{
    public List<TenantId> Answered { get; } = [];

    public Task<IReadOnlyList<TenantId>> ListDueAsync(string part, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<TenantId>>(due);

    public Task AnswerAsync(TenantId tenant, string part, CancellationToken cancellationToken)
    {
        Answered.Add(tenant);
        return Task.CompletedTask;
    }

    public Task AskAsync(TenantId tenant, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<TenantErasure?> FindAsync(TenantId tenant, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
