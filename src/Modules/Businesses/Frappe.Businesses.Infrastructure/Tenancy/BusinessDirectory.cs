using Frappe.Platform.Application.Abstractions.Tenancy;
using Npgsql;
using NpgsqlTypes;

namespace Frappe.Businesses.Infrastructure.Tenancy;

/// <summary>
/// The businesses, as the platform asks about them outside of any unit of work: a job that visits each one, a message
/// that has to know whether its tenant is still there.
/// </summary>
internal sealed class BusinessDirectory(NpgsqlDataSource dataSource) : ITenantDirectory
{
    internal const string ListActive = $"{Page} AND {Active} ORDER BY id LIMIT $2";

    internal const string ListKept = $"{Page} AND {Kept} ORDER BY id LIMIT $2";

    internal const string Exists = $"SELECT EXISTS (SELECT 1 FROM businesses.businesses WHERE id = $1 AND {Kept})";

    internal const string IsActive = $"SELECT EXISTS (SELECT 1 FROM businesses.businesses WHERE id = $1 AND {Active})";

    /// <summary>Something is kept of every business but the erased.</summary>
    private const string Kept = "erased_at IS NULL";

    private const string Active = $"{Kept} AND closed_at IS NULL AND suspended_at IS NULL AND archived_at IS NULL";

    private const string Page = "SELECT id FROM businesses.businesses WHERE ($1 IS NULL OR id > $1)";

    public Task<IReadOnlyList<TenantId>> ListActiveAsync(
        TenantId? after,
        int limit,
        CancellationToken cancellationToken
    ) => ListAsync(ListActive, after, limit, cancellationToken);

    public Task<IReadOnlyList<TenantId>> ListKeptAsync(
        TenantId? after,
        int limit,
        CancellationToken cancellationToken
    ) => ListAsync(ListKept, after, limit, cancellationToken);

    public Task<bool> ExistsAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        IsAsync(Exists, tenantId, cancellationToken);

    public Task<bool> IsActiveAsync(TenantId tenantId, CancellationToken cancellationToken) =>
        IsAsync(IsActive, tenantId, cancellationToken);

    private async Task<IReadOnlyList<TenantId>> ListAsync(
        string sql,
        TenantId? after,
        int limit,
        CancellationToken cancellationToken
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        await using var list = dataSource.CreateCommand(sql);
        list.Parameters.Add(
            new() { Value = after is { } last ? last.Value : DBNull.Value, NpgsqlDbType = NpgsqlDbType.Uuid }
        );
        list.Parameters.Add(new() { Value = limit });
        await using var rows = await list.ExecuteReaderAsync(cancellationToken);
        List<TenantId> tenants = [];
        while (await rows.ReadAsync(cancellationToken))
            tenants.Add(new(rows.GetGuid(0)));

        return tenants;
    }

    private async Task<bool> IsAsync(string sql, TenantId tenant, CancellationToken cancellationToken)
    {
        await using var ask = dataSource.CreateCommand(sql);
        ask.Parameters.Add(new() { Value = tenant.Value });
        return await ask.ExecuteScalarAsync(cancellationToken) is true;
    }
}
