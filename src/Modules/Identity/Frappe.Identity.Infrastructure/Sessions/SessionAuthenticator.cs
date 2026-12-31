using System.Security.Cryptography;
using Frappe.Identity.Application;
using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Persistence;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Frappe.Identity.Infrastructure.Sessions;

/// <summary>
/// Reads who holds a token. Every request asks the database, so a session that was closed stops working on the next
/// one: nothing is kept in memory. It runs before any unit of work, on a connection of its own.
/// </summary>
internal sealed partial class SessionAuthenticator(
    NpgsqlDataSource dataSource,
    IPersonalReader personal,
    TimeProvider time,
    ILogger<SessionAuthenticator> logger
) : IAuthenticator
{
    /// <summary>
    /// How old the last use may get before it is written again: a session that works all day is a few writes.
    /// </summary>
    public static readonly TimeSpan Precision = TimeSpan.FromMinutes(5);

    private const string Find = """
        SELECT session.id, session.subject_id, session.proven_at, session.last_used_at, account.given_name, account.family_name
        FROM identity.sessions AS session
        JOIN identity.subjects AS subject ON subject.id = session.subject_id
        LEFT JOIN identity.accounts AS account ON account.id = session.subject_id
        WHERE session.token_hash = $1
          AND session.last_used_at > $2
          AND session.opened_at > $3
          AND session.proven_at >= subject.sessions_valid_from
        """;

    // Whoever holds it is another request that uses it, or one that closes it: nobody waits for them to be let in.
    private const string Touch = """
        UPDATE identity.sessions SET last_used_at = $1
        WHERE id = (SELECT id FROM identity.sessions WHERE id = $2 AND last_used_at <= $3 FOR NO KEY UPDATE SKIP LOCKED)
        """;

    public string Scheme => "Bearer";

    public async ValueTask<ICurrentPrincipal?> AuthenticateAsync(
        Credential credential,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(credential);
        var principal = SessionToken.Read(credential.Value) is { } token
            ? await FindAsync(token, cancellationToken)
            : null;
        IdentityTelemetry.TokenRead(good: principal is not null);
        return principal;
    }

    private async Task<SessionPrincipal?> FindAsync(SessionToken token, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var (usedAfter, openedAfter) = Session.LiveAt(now);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        SessionPrincipal principal;
        DateTimeOffset lastUsedAt;
        await using (var find = new NpgsqlCommand(Find, connection))
        {
            find.Parameters.Add(new() { Value = token.Hash() });
            find.Parameters.Add(new() { Value = usedAfter });
            find.Parameters.Add(new() { Value = openedAfter });
            await using var row = await find.ExecuteReaderAsync(cancellationToken);
            if (!await row.ReadAsync(cancellationToken))
                return null;

            var subject = row.GetGuid(1);
            principal = new(
                subject,
                row.GetGuid(0),
                await NameAsync(row, subject, cancellationToken),
                await row.GetFieldValueAsync<DateTimeOffset>(2, cancellationToken)
            );
            lastUsedAt = await row.GetFieldValueAsync<DateTimeOffset>(3, cancellationToken);
        }

        if (now - lastUsedAt >= Precision)
        {
            await using var touch = new NpgsqlCommand(Touch, connection);
            touch.Parameters.Add(new() { Value = now });
            touch.Parameters.Add(new() { Value = principal.Session });
            touch.Parameters.Add(new() { Value = now - Precision });
            await touch.ExecuteNonQueryAsync(cancellationToken);
        }

        return principal;
    }

    /// <summary>How they call themselves; none when they have no account.</summary>
    private async Task<string?> NameAsync(NpgsqlDataReader row, Guid subject, CancellationToken cancellationToken)
    {
        List<string> names = [];
        foreach (var column in (string[])["given_name", "family_name"])
        {
            var ordinal = row.GetOrdinal(column);
            var stored = await row.IsDBNullAsync(ordinal, cancellationToken) ? null : row.GetString(ordinal);
            if (Read(column, subject, stored) is { } name)
                names.Add(name);
        }

        return names.Count == 0 ? null : string.Join(' ', names);
    }

    /// <summary>
    /// The name only says who acts, and the id already does. One that cannot be read, such as one written with a key
    /// this replica does not have yet, keeps nobody out.
    /// </summary>
    private string? Read(string column, Guid subject, string? stored)
    {
        try
        {
            return personal.ReadInNoTenant("identity.accounts", column, subject, stored);
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException)
        {
            Log.UnreadableName(logger, exception, column, subject);
            return null;
        }
    }

    private static partial class Log
    {
        [LoggerMessage(
            Level = LogLevel.Error,
            Message = "The {Column} of the account {Subject} cannot be decrypted; its session goes on without it."
        )]
        public static partial void UnreadableName(ILogger logger, Exception exception, string column, Guid subject);
    }
}
