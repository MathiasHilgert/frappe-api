using Frappe.Businesses.Application;
using Frappe.Businesses.Domain.Businesses;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Npgsql;

namespace Frappe.Businesses.Infrastructure.Tenancy;

/// <summary>
/// A business is entered by its owners and by nobody else. It asks the database on every request, so whoever stops owning
/// one is out with the next: nothing is kept in memory. It runs before any unit of work, on a connection of its own.
/// </summary>
internal sealed class OwnerAuthorizer(NpgsqlDataSource dataSource) : IAuthorizer
{
    internal const string Find = """
        SELECT business.primary_owner_id = owner.person_id, business.closed_at, business.closes_on, business.suspended_at
        FROM businesses.owners AS owner
        JOIN businesses.businesses AS business ON business.id = owner.business_id
        WHERE owner.business_id = $1 AND owner.person_id = $2
          AND business.archived_at IS NULL AND business.erased_at IS NULL
        """;

    /// <summary>
    /// In seconds. It reads one row by its key: when it takes this long something holds the table, and whoever waits is better
    /// told, and counted, than left there.
    /// </summary>
    private const int Patience = 5;

    public async ValueTask<Membership?> FindMembershipAsync(
        ICurrentPrincipal principal,
        TenantId tenant,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(principal);

        // Whoever owns something has an account, and the id of an account is a UUID.
        if (!Guid.TryParse(principal.SubjectId, out var person))
            return null;

        try
        {
            var membership = await ReadAsync(tenant, person, cancellationToken);
            BusinessesTelemetry.OwnershipRead(answered: true);
            return membership;
        }
        catch (NpgsqlException)
        {
            BusinessesTelemetry.OwnershipRead(answered: false);
            throw;
        }
    }

    public bool IsAllowed(AuthorizationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return request.Policy.AdmitsAnyone
            || (
                request is { Policy: PermissionAttribute, Membership: OwnerMembership owner }
                && owner.Allows(request.Message)
            );
    }

    private static Task<DateTimeOffset?> DateAsync(
        NpgsqlDataReader row,
        int column,
        CancellationToken cancellationToken
    ) => row.GetFieldValueAsync<DateTimeOffset?>(column, cancellationToken);

    private async Task<OwnerMembership?> ReadAsync(TenantId tenant, Guid person, CancellationToken cancellationToken)
    {
        await using var find = dataSource.CreateCommand(Find);
        find.CommandTimeout = Patience;
        find.Parameters.Add(new() { Value = tenant.Value });
        find.Parameters.Add(new() { Value = person });
        await using var row = await find.ExecuteReaderAsync(cancellationToken);
        if (!await row.ReadAsync(cancellationToken))
            return null;

        BusinessLife life = new(
            await DateAsync(row, 1, cancellationToken),
            await DateAsync(row, 2, cancellationToken),
            await DateAsync(row, 3, cancellationToken),
            ArchivedAt: null,
            ErasedAt: null
        );
        return new OwnerMembership(row.GetBoolean(0) ? OwnerRole.PrimaryOwner : OwnerRole.Owner, life.State);
    }
}
