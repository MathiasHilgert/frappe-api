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

    /// <summary>Renews a column in short transactions, until no value of an older key is left.</summary>
    /// <param name="column">The column.</param>
    /// <param name="tenant">Whose rows; <see langword="null"/> for a column of no tenant.</param>
    /// <param name="cancellationToken">Stops between two batches.</param>
    /// <returns>How many values could not be read with any configured key. They are left as they are.</returns>
    public async Task<int> ReencryptAsync(PersonalColumn column, TenantId? tenant, CancellationToken cancellationToken)
    {
        while (true)
        {
            await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            if (tenant is { } owner)
                await EnterAsync(connection, transaction, owner, cancellationToken);

            var rows = await ClaimAsync(connection, transaction, column, cancellationToken);
            var unreadable = 0;
            foreach (var (key, stored) in rows)
            {
                if (Renew(column, tenant, key, stored) is { } renewed)
                    await StoreAsync(connection, transaction, column, key, renewed, cancellationToken);
                else
                    unreadable++;
            }

            await transaction.CommitAsync(cancellationToken);

            // A full batch that moved nothing would be read again forever.
            if (rows.Count < BatchSize || unreadable == rows.Count)
                return unreadable;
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

    /// <summary>A row someone is changing now is skipped: the next run finds it.</summary>
    private async Task<List<(object[] Key, string Stored)>> ClaimAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        PersonalColumn column,
        CancellationToken cancellationToken
    )
    {
        var key = string.Join(", ", column.Key.Select(name => $"\"{name}\""));
        await using var command = new NpgsqlCommand(
            $"""
            SELECT "{column.Name}", {key} FROM {column.QuotedTable}
            WHERE split_part("{column.Name}", ':', 1) <> $1
            LIMIT {BatchSize}
            FOR UPDATE SKIP LOCKED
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
    }
}
