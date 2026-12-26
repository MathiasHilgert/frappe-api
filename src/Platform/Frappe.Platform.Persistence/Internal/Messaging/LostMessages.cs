using System.Diagnostics.CodeAnalysis;
using Frappe.Platform.Messaging;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>
/// Hands the relay again the scheduled messages that were due a while ago and that a consumer never recorded: it gave
/// up on them, or the stream lost them. The id is the same, so the inbox drops a copy that arrives after all.
/// </summary>
internal sealed class LostMessages(NpgsqlDataSource dataSource)
{
    private const int BatchSize = 1000;
    private const int MaxBatches = 50;

    /// <summary>Longer than a message is delivered again for, which is about 13 minutes: before that it may still come.</summary>
    private static readonly TimeSpan LostAfter = TimeSpan.FromMinutes(30);

    /// <summary>After a day a dead letter waits for a person.</summary>
    private static readonly TimeSpan GivenUpAfter = TimeSpan.FromDays(1);

    /// <summary>
    /// The wait doubles with every attempt, so a message that can never be handled leaves six more dead letters, not
    /// one per tick. It goes in short transactions: a stream that was lost may have held thousands.
    /// </summary>
    /// <returns>How many are sent again.</returns>
    public async Task<int> SendAgainAsync(
        string module,
        IReadOnlyList<SubscriberDescriptor> subscribers,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var sent = 0;
        for (var batch = 0; batch < MaxBatches; batch++)
        {
            var count = await SendBatchAsync(module, subscribers, now, cancellationToken);
            sent += count;
            if (count < BatchSize)
                break;
        }

        return sent;
    }

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "Only the table names are interpolated: a quoted module name from the host's module list. Every value is a parameter."
    )]
    private async Task<int> SendBatchAsync(
        string module,
        IReadOnlyList<SubscriberDescriptor> subscribers,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var outbox = Sql.Table(module, MessagingTables.Outbox);
        await using var command = dataSource.CreateCommand(
            $"""
            UPDATE {outbox} SET published_at = NULL
            WHERE id = ANY(ARRAY(
                SELECT id FROM {outbox} AS sent
                WHERE deliver_at > $1 AND deliver_at <= $2 AND error IS NULL
                  AND published_at <= $3 - greatest($3 - $2, published_at - deliver_at)
                  AND EXISTS (
                      SELECT 1 FROM unnest($4, $5) AS handler (subject, consumer)
                      WHERE handler.subject = sent.subject AND NOT EXISTS (
                          SELECT 1 FROM {Sql.Table(module, MessagingTables.Inbox)} AS handled
                          WHERE handled.consumer = handler.consumer AND handled.message_id = sent.id::text))
                ORDER BY deliver_at
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED))
            """
        );
        command.Parameters.Add(new NpgsqlParameter { Value = now - GivenUpAfter });
        command.Parameters.Add(new NpgsqlParameter { Value = now - LostAfter });
        command.Parameters.Add(new NpgsqlParameter { Value = now });
        command.Parameters.Add(
            new NpgsqlParameter { Value = subscribers.Select(subscriber => subscriber.Message.Subject).ToArray() }
        );
        command.Parameters.Add(
            new NpgsqlParameter { Value = subscribers.Select(subscriber => subscriber.Consumer).ToArray() }
        );
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
