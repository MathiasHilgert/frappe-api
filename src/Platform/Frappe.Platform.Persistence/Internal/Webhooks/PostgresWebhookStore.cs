using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Application.Abstractions.Webhooks;
using Frappe.Platform.Messaging;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Webhooks;

/// <summary>
/// Claims stored webhooks with <c>FOR UPDATE SKIP LOCKED</c>, so Worker replicas share them, and writes their
/// messages to the outbox in the transaction that marks them processed. A webhook marked with an error keeps its
/// payload; clearing the error puts it back in the queue.
/// </summary>
[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Only the table name is interpolated: a quoted module name from the host's module list. Every value is a parameter."
)]
internal sealed partial class PostgresWebhookStore(
    NpgsqlDataSource dataSource,
    IServiceScopeFactory scopes,
    MessageCatalog catalog,
    WebhookPayloadProtector protector,
    TimeProvider time,
    ILogger<PostgresWebhookStore> logger
) : IWebhookStore
{
    public async ValueTask<int> RelayAsync(string moduleName, int batchSize, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var translators = scope
            .ServiceProvider.GetServices<IWebhookTranslator>()
            .ToDictionary(translator => translator.Provider, StringComparer.Ordinal);
        if (translators.Count == 0)
            return 0;

        var table = Sql.Table(moduleName, MessagingTables.WebhookInbox);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        // A provider this host cannot translate stays in the queue: during a deployment, a newer host takes it.
        var batch = await ClaimAsync(
            connection,
            transaction,
            table,
            [.. translators.Keys],
            batchSize,
            cancellationToken
        );
        if (batch.Count == 0)
            return 0;

        List<OutboxEntry> entries = [];
        await using var marks = new NpgsqlBatch(connection, transaction);
        foreach (var webhook in batch)
        {
            var notification = new WebhookNotification(moduleName, webhook.Provider, webhook.NotificationId);
            var (tenant, entry, refusal) = Translate(notification, webhook, translators[webhook.Provider]);
            if (refusal is not null)
            {
                Log.Refused(logger, webhook.Provider, webhook.NotificationId, refusal);
                marks.BatchCommands.Add(MarkRefused(table, webhook, refusal));
                continue;
            }

            if (entry is not null)
            {
                entries.Add(entry);
                Log.Relayed(logger, webhook.Provider, webhook.NotificationId, entry.Envelope.Id);
            }

            marks.BatchCommands.Add(MarkProcessed(table, webhook, tenant, time.GetUtcNow()));
        }

        await OutboxWriter.WriteAsync(connection, transaction, entries, cancellationToken);
        await marks.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return batch.Count;
    }

    private static async ValueTask<List<Stored>> ClaimAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string table,
        string[] providers,
        int batchSize,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(
            $"""
            SELECT provider, notification_id, coalesce(payload, ''), coalesce(key_id, '')
            FROM {table}
            WHERE processed_at IS NULL AND error IS NULL AND provider = ANY($1)
            ORDER BY received_at
            LIMIT $2
            FOR UPDATE SKIP LOCKED
            """,
            connection,
            transaction
        );
        command.Parameters.Add(new NpgsqlParameter { Value = providers });
        command.Parameters.Add(new NpgsqlParameter { Value = batchSize });
        List<Stored> batch = [];
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            batch.Add(
                new(
                    reader.GetString(0),
                    reader.GetString(1),
                    await reader.GetFieldValueAsync<byte[]>(2, cancellationToken),
                    reader.GetString(3)
                )
            );
        }

        return batch;
    }

    private static NpgsqlBatchCommand MarkProcessed(string table, Stored webhook, TenantId? tenant, DateTimeOffset now)
    {
        var mark = new NpgsqlBatchCommand(
            $"""
            UPDATE {table} SET tenant_id = $3, processed_at = $4, payload = NULL, key_id = NULL
            WHERE provider = $1 AND notification_id = $2
            """
        );
        AddKey(mark, webhook);
        mark.Parameters.Add(
            new NpgsqlParameter
            {
                Value = tenant is { } known ? known.Value : DBNull.Value,
                NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Uuid,
            }
        );
        mark.Parameters.Add(new NpgsqlParameter { Value = now });
        return mark;
    }

    private static NpgsqlBatchCommand MarkRefused(string table, Stored webhook, string refusal)
    {
        var mark = new NpgsqlBatchCommand(
            $"UPDATE {table} SET error = $3 WHERE provider = $1 AND notification_id = $2"
        );
        AddKey(mark, webhook);
        mark.Parameters.Add(new NpgsqlParameter { Value = refusal });
        return mark;
    }

    private static void AddKey(NpgsqlBatchCommand command, Stored webhook)
    {
        command.Parameters.Add(new NpgsqlParameter { Value = webhook.Provider });
        command.Parameters.Add(new NpgsqlParameter { Value = webhook.NotificationId });
    }

    /// <summary>Everything that can go wrong with one webhook happens here, in memory, and refuses only that one.</summary>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Reading the same bytes again fails the same way, so the webhook is refused; its neighbours are not."
    )]
    private Outcome Translate(WebhookNotification notification, Stored webhook, IWebhookTranslator translator)
    {
        try
        {
            var payload = protector.Unprotect(notification, webhook.KeyId, webhook.Payload);
            var translation = translator.Translate(payload);
            if (translation is not { Tenant: { } tenant, Message: { } message })
                return new(Tenant: null, Entry: null, translation.Refusal);

            var described = catalog.Describe(message.GetType());
            if (!string.Equals(described.Module, notification.Module, StringComparison.Ordinal))
            {
                return Outcome.Refused(
                    $"{message.GetType().Name} is private to the module '{described.Module}' and cannot be sent from '{notification.Module}'."
                );
            }

            if (described.IsGlobal)
                return Outcome.Refused($"{message.GetType().Name} belongs to no tenant, and a webhook is of one.");

            var envelope = Envelope(notification.Module, described, tenant);
            return new(tenant, new(notification.Module, envelope, MessageJson.Serialize(message)), Refusal: null);
        }
        catch (CryptographicException exception)
        {
            Log.Unreadable(logger, exception, notification.Provider, notification.NotificationId);
            return Outcome.Refused("The stored payload could not be decrypted.");
        }
        catch (Exception exception)
        {
            Log.Unreadable(logger, exception, notification.Provider, notification.NotificationId);
            return Outcome.Refused($"The translation failed with {exception.GetType().Name}.");
        }
    }

    private MessageEnvelope Envelope(string module, MessageDescriptor message, TenantId tenant)
    {
        var now = time.GetUtcNow();
        return new()
        {
            Id = Guid.CreateVersion7(now).ToString("D"),
            Source = $"{MessageDescriptor.SubjectPrefix}.{module}",
            Type = message.Subject,
            Time = now,
            TenantId = tenant,
            CorrelationId = Guid.NewGuid().ToString("N"),
            TraceParent = Activity.Current?.Id,
        };
    }

    private sealed record Stored(string Provider, string NotificationId, byte[] Payload, string KeyId);

    /// <summary>What became of one webhook: a message, nothing (the module ignores it) or a refusal.</summary>
    private sealed record Outcome(TenantId? Tenant, OutboxEntry? Entry, string? Refusal)
    {
        public static Outcome Refused(string reason) => new(Tenant: null, Entry: null, reason);
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Information,
            Message = "The webhook {NotificationId} of {Provider} became message {MessageId}"
        )]
        public static partial void Relayed(ILogger logger, string provider, string notificationId, string messageId);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The webhook {NotificationId} of {Provider} was refused and keeps its payload: {Reason}"
        )]
        public static partial void Refused(ILogger logger, string provider, string notificationId, string reason);

        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The webhook {NotificationId} of {Provider} could not be read"
        )]
        public static partial void Unreadable(
            ILogger logger,
            Exception exception,
            string provider,
            string notificationId
        );
    }
}
