using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Triggers;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Webhooks;

/// <summary>
/// The webhook inbox of a module, written on a connection of its own: there is no tenant yet, so there is no
/// unit of work either. One statement stores a payload or finds it already there.
/// </summary>
[SuppressMessage(
    "Security",
    "CA2100:Review SQL queries for security vulnerabilities",
    Justification = "Only the table name is interpolated: a quoted module name from the host's module list. Every value is a parameter."
)]
internal sealed class PostgresWebhookInbox(
    NpgsqlDataSource dataSource,
    WebhookPayloadProtector protector,
    TimeProvider time
) : IWebhookInbox
{
    public async ValueTask<bool> StoreAsync(
        WebhookNotification notification,
        ReadOnlyMemory<byte> payload,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(notification);
        var (keyId, value) = protector.Protect(notification, payload.Span);

        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            $"""
            INSERT INTO {Table(notification)} (provider, notification_id, payload, key_id, received_at)
            VALUES ($1, $2, $3, $4, $5)
            ON CONFLICT (provider, notification_id) DO NOTHING
            """,
            connection
        );
        command.Parameters.Add(new NpgsqlParameter { Value = notification.Provider });
        command.Parameters.Add(new NpgsqlParameter { Value = notification.NotificationId });
        command.Parameters.Add(new NpgsqlParameter { Value = value });
        command.Parameters.Add(new NpgsqlParameter { Value = keyId });
        command.Parameters.Add(new NpgsqlParameter { Value = time.GetUtcNow() });
        return await command.ExecuteNonQueryAsync(cancellationToken) == 1;
    }

    private static string Table(WebhookNotification notification) =>
        Sql.Table(notification.Module, MessagingTables.WebhookInbox);
}
