using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Personal;

/// <summary>
/// Moves the values of one tenant, or of none, that an older key protects to the current one. It changes the ciphertext and
/// nothing else: the value is the same, so neither the version nor the audit columns of the row move.
/// </summary>
[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Only table and column names of the EF models are interpolated. Every value is a parameter."
)]
internal sealed partial class PersonalDataReencryptor(
    NpgsqlDataSource dataSource,
    PersonalDataProtector protector,
    ILogger<PersonalDataReencryptor> logger
)
{
    internal const int BatchSize = 500;

    /// <summary>How long one row is waited for, in the words of PostgreSQL.</summary>
    internal const string LongestWait = "5s";

    /// <summary>
    /// Renews a column in short transactions, until no value of an older key is left. A row somebody is changing is
    /// left for the end, and waited for then: one that was forgotten could not be read once its key is retired. One
    /// held for longer than <see cref="LongestWait"/> stops no other column: it is said, and the next run finds it.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="tenant">Whose rows; <see langword="null"/> for a column of no tenant.</param>
    /// <param name="cancellationToken">Stops between two batches.</param>
    /// <returns>
    /// How many values could not be read with any configured key, and whether somebody held a row all along. Both are
    /// left as they are.
    /// </returns>
    public async Task<(int Unreadable, bool IsHeld)> ReencryptAsync(
        PersonalColumn column,
        TenantId? tenant,
        CancellationToken cancellationToken
    )
    {
        var waits = false;
        var unreadable = 0;
        while (true)
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            if (tenant is { } owner)
                await EnterAsync(connection, transaction, owner, cancellationToken);

            List<(object[] Key, string Stored)> rows;
            try
            {
                rows = await ClaimAsync(connection, transaction, column, waits, cancellationToken);
            }
            catch (PostgresException exception)
                when (string.Equals(exception.SqlState, PostgresErrorCodes.LockNotAvailable, StringComparison.Ordinal))
            {
                Log.Held(logger, exception, column.Table, column.Name);
                return (unreadable, IsHeld: true);
            }

            unreadable = 0;
            foreach (var (key, stored) in rows)
            {
                if (Renew(column, tenant, key, stored) is { } renewed)
                    await StoreAsync(connection, transaction, column, key, renewed, cancellationToken);
                else
                    unreadable++;
            }

            await transaction.CommitAsync(cancellationToken);

            // A full batch that moved nothing would be read again forever.
            if (rows.Count == BatchSize && unreadable < rows.Count)
                continue;

            if (waits)
                return (unreadable, IsHeld: false);

            waits = true;
        }
    }

    private static async Task EnterAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        TenantId tenant,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(
            "SELECT set_config('app.tenant_id', $1, true)",
            connection,
            transaction
        );
        command.Parameters.Add(new NpgsqlParameter { Value = tenant.Value.ToString("D") });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task StoreAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PersonalColumn column,
        object[] key,
        string renewed,
        CancellationToken cancellationToken
    )
    {
        var row = string.Join(" AND ", column.Key.Select((name, index) => $"\"{name}\" = ${index + 2}"));
        await using var command = new NpgsqlCommand(
            $"UPDATE {column.QuotedTable} SET \"{column.Name}\" = $1 WHERE {row}",
            connection,
            transaction
        );
        command.Parameters.Add(new NpgsqlParameter { Value = renewed });
        foreach (var part in key)
            command.Parameters.Add(new NpgsqlParameter { Value = part });

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>A batch of values of an older key, held until the transaction ends.</summary>
    private async Task<List<(object[] Key, string Stored)>> ClaimAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PersonalColumn column,
        bool waits,
        CancellationToken cancellationToken
    )
    {
        await using var limit = new NpgsqlCommand(
            "SELECT set_config('lock_timeout', $1, true)",
            connection,
            transaction
        );
        limit.Parameters.Add(new NpgsqlParameter { Value = LongestWait });
        await limit.ExecuteNonQueryAsync(cancellationToken);

        var key = string.Join(", ", column.Key.Select(name => $"\"{name}\""));
        await using var command = new NpgsqlCommand(
            $"""
            SELECT "{column.Name}", {key} FROM {column.QuotedTable}
            WHERE split_part("{column.Name}", ':', 1) <> $1
            LIMIT {BatchSize}
            FOR UPDATE {(waits ? string.Empty : "SKIP LOCKED")}
            """,
            connection,
            transaction
        );
        command.Parameters.Add(new NpgsqlParameter { Value = protector.CurrentKeyId });

        List<(object[] Key, string Stored)> rows = [];
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            rows.Add(([.. column.Key.Select((_, index) => reader.GetValue(index + 1))], reader.GetString(0)));

        return rows;
    }

    private string? Renew(PersonalColumn column, TenantId? tenant, object[] key, string stored)
    {
        var row = string.Join(',', key.Select(part => Convert.ToString(part, CultureInfo.InvariantCulture)));
        PersonalLocation location = new(column.Table, column.Name, row);
        var owner = tenant?.Value ?? PersonalDataProtector.NoTenant;
        try
        {
            return protector.Protect(owner, location, protector.Unprotect(owner, location, stored));
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            Log.Unreadable(logger, exception, location.ToString());
            return null;
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The personal value at {Location} cannot be decrypted with any configured key; it was left as it is."
        )]
        public static partial void Unreadable(ILogger logger, Exception exception, string location);

        [LoggerMessage(
            Level = LogLevel.Warning,
            Message = "Somebody holds a row of {Table}: its {Column} still has an older key, which must not be retired yet."
        )]
        public static partial void Held(ILogger logger, Exception exception, string table, string column);
    }
}
