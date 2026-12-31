using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Persistence.Internal.Personal;
using Frappe.Platform.Persistence.Migrations;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;

namespace Frappe.Platform.Persistence.Internal.Idempotency;

/// <summary>
/// Idempotency keys in <c>platform.idempotency_keys</c>, a tenant-owned table under row-level security. Every
/// instant comes from the platform clock, never from the database's. What was answered may say a personal value, so its
/// body is stored as ciphertext, bound to its key.
/// </summary>
[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Only constant schema and table names are interpolated. Every value is a parameter."
)]
internal sealed class PostgresIdempotencyStore(
    UnitOfWorkConnection unitOfWork,
    NpgsqlDataSource dataSource,
    PersonalDataProtector protector,
    IOptions<IdempotencyOptions> options,
    TimeProvider time
) : IIdempotencyStore
{
    private const string InProgress = "in_progress";
    private const string Completed = "completed";
    private const string Table = $"{PlatformSchema.Name}.{PlatformSchema.IdempotencyKeys}";
    private const string Owner = "tenant_id = $1 AND principal = $2 AND key = $3";

    // A key is taken when it is new, when its holder's lease expired, or when it outlived its time to live.
    private const string ReserveSql = $"""
        INSERT INTO {Table} AS held
            (tenant_id, principal, key, holder, request_hash, status, lease_expires_at, created_at, expires_at)
        VALUES ($1, $2, $3, $4, $5, '{InProgress}', $6, $7, $8)
        ON CONFLICT (tenant_id, principal, key) DO UPDATE SET
            holder = EXCLUDED.holder,
            request_hash = EXCLUDED.request_hash,
            status = EXCLUDED.status,
            lease_expires_at = EXCLUDED.lease_expires_at,
            response_status = NULL,
            response_headers = NULL,
            response_body = NULL,
            created_at = EXCLUDED.created_at,
            expires_at = EXCLUDED.expires_at
        WHERE (held.status = '{InProgress}' AND held.lease_expires_at <= $7) OR held.expires_at <= $7
        RETURNING 1
        """;

    private const string FindSql = $"""
        SELECT request_hash, status, response_status, response_headers::text, response_body
        FROM {Table} WHERE {Owner}
        """;

    // Only the arrival that holds the key completes or releases it: one whose lease expired changes nothing.
    private const string CompleteSql = $"""
        UPDATE {Table} SET
            status = '{Completed}', response_status = $5, response_headers = $6, response_body = $7
        WHERE {Owner} AND holder = $4 AND status = '{InProgress}'
        """;

    private const string ReleaseSql = $"DELETE FROM {Table} WHERE {Owner} AND holder = $4 AND status = '{InProgress}'";

    public ValueTask<IdempotencyReservation> ReserveAsync(
        IdempotencyRequest request,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = time.GetUtcNow();
        return SeparatelyAsync(
            request.Tenant,
            async (connection, transaction) =>
            {
                await using (var reserve = Command(ReserveSql, connection, transaction, request))
                {
                    reserve.Parameters.Add(new NpgsqlParameter { Value = request.Holder });
                    reserve.Parameters.Add(new NpgsqlParameter { Value = request.RequestHash });
                    reserve.Parameters.Add(new NpgsqlParameter { Value = now + options.Value.Lease });
                    reserve.Parameters.Add(new NpgsqlParameter { Value = now });
                    reserve.Parameters.Add(new NpgsqlParameter { Value = now + options.Value.TimeToLive });
                    if (await reserve.ExecuteScalarAsync(cancellationToken) is not null)
                        return new IdempotencyReservation(IdempotencyState.Held);
                }

                var (hash, response) = await FindAsync(connection, transaction, request, cancellationToken);
                if (hash is not null && !string.Equals(hash, request.RequestHash, StringComparison.Ordinal))
                    return new IdempotencyReservation(IdempotencyState.Mismatch);

                return response is null
                    ? new IdempotencyReservation(IdempotencyState.InProgress)
                    : new IdempotencyReservation(IdempotencyState.Completed, response);
            },
            cancellationToken
        );
    }

    public ValueTask<IdempotentResponse?> FindCompletedAsync(
        IdempotencyRequest request,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(request);
        return SeparatelyAsync(
            request.Tenant,
            async (connection, transaction) =>
            {
                var (hash, response) = await FindAsync(connection, transaction, request, cancellationToken);
                return string.Equals(hash, request.RequestHash, StringComparison.Ordinal) ? response : null;
            },
            cancellationToken
        );
    }

    public async ValueTask<bool> CompleteAsync(
        IdempotencyRequest request,
        IdempotentResponse response,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(response);
        await using var command = Complete(unitOfWork.Connection, unitOfWork.Transaction, request, response);
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    public async ValueTask CompleteSeparatelyAsync(
        IdempotencyRequest request,
        IdempotentResponse response,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(response);
        await SeparatelyAsync(
            request.Tenant,
            async (connection, transaction) =>
            {
                await using var command = Complete(connection, transaction, request, response);
                return await command.ExecuteNonQueryAsync(cancellationToken);
            },
            cancellationToken
        );
    }

    public async ValueTask ReleaseAsync(IdempotencyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await SeparatelyAsync(
            request.Tenant,
            async (connection, transaction) =>
            {
                await using var command = Command(ReleaseSql, connection, transaction, request);
                command.Parameters.Add(new NpgsqlParameter { Value = request.Holder });
                return await command.ExecuteNonQueryAsync(cancellationToken);
            },
            cancellationToken
        );
    }

    private static PersonalLocation PlaceOf(IdempotencyRequest request) =>
        new(Table, "response_body", $"{request.Principal}\n{request.Key}");

    private static NpgsqlCommand Command(
        string sql,
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        IdempotencyRequest request
    )
    {
        var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.Add(new NpgsqlParameter { Value = request.Tenant.Value });
        command.Parameters.Add(new NpgsqlParameter { Value = request.Principal });
        command.Parameters.Add(new NpgsqlParameter { Value = request.Key });
        return command;
    }

    private NpgsqlCommand Complete(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        IdempotencyRequest request,
        IdempotentResponse response
    )
    {
        var command = Command(CompleteSql, connection, transaction, request);
        command.Parameters.Add(new NpgsqlParameter { Value = request.Holder });
        command.Parameters.Add(new NpgsqlParameter { Value = response.StatusCode });
        command.Parameters.Add(
            new NpgsqlParameter
            {
                Value = JsonSerializer.Serialize(response.Headers),
                NpgsqlDbType = NpgsqlDbType.Jsonb,
            }
        );
        command.Parameters.Add(
            new NpgsqlParameter
            {
                Value = Encoding.ASCII.GetBytes(
                    protector.Protect(request.Tenant.Value, PlaceOf(request), response.Body.Span)
                ),
            }
        );
        return command;
    }

    private async Task<(string? Hash, IdempotentResponse? Response)> FindAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        IdempotencyRequest request,
        CancellationToken cancellationToken
    )
    {
        await using var find = Command(FindSql, connection, transaction, request);
        await using var reader = await find.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
            return (null, null);

        var hash = reader.GetString(0);
        if (!string.Equals(reader.GetString(1), Completed, StringComparison.Ordinal))
            return (hash, null);

        var headers = JsonSerializer.Deserialize<Dictionary<string, string>>(reader.GetString(3))!;
        return (
            hash,
            new IdempotentResponse(
                reader.GetInt32(2),
                headers,
                protector.UnprotectBytes(
                    request.Tenant.Value,
                    PlaceOf(request),
                    Encoding.ASCII.GetString(await reader.GetFieldValueAsync<byte[]>(4, cancellationToken))
                )
            )
        );
    }

    /// <summary>One short transaction of its own, with the tenant set so row-level security lets the row through.</summary>
    private async ValueTask<T> SeparatelyAsync<T>(
        TenantId tenant,
        Func<NpgsqlConnection, NpgsqlTransaction, Task<T>> work,
        CancellationToken cancellationToken
    )
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (
            var setTenant = new NpgsqlCommand(
                $"SELECT set_config('{RowLevelSecurity.TenantSetting}', $1, true)",
                connection,
                transaction
            )
        )
        {
            setTenant.Parameters.Add(new NpgsqlParameter { Value = tenant.ToString() });
            await setTenant.ExecuteNonQueryAsync(cancellationToken);
        }

        var result = await work(connection, transaction);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
