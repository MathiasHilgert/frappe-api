using Frappe.Identity.Application;
using Frappe.Identity.Domain.Sessions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Npgsql;

namespace Frappe.Identity.Infrastructure.Sessions;

/// <summary>
/// Reads who holds a token. Every request asks the database, so a session that was closed stops working on the next
/// one: nothing is kept in memory. It runs before any unit of work, on a connection of its own.
/// </summary>
internal sealed class SessionAuthenticator(NpgsqlDataSource dataSource, TimeProvider time) : IAuthenticator
{
    /// <summary>
    /// How old the last use may get before it is written again: a session that works all day is a few writes.
    /// </summary>
    public static readonly TimeSpan Precision = TimeSpan.FromMinutes(5);

    private const string Find = """
        SELECT session.id, session.subject_id, session.proven_at, session.last_used_at
        FROM identity.sessions AS session
        JOIN identity.subjects AS subject ON subject.id = session.subject_id
        WHERE session.token_hash = $1
          AND session.last_used_at > $2
          AND session.opened_at > $3
          AND session.proven_at >= subject.sessions_valid_from
        """;

    private const string Touch = "UPDATE identity.sessions SET last_used_at = $1 WHERE id = $2 AND last_used_at <= $3";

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

            principal = new(
                row.GetGuid(1),
                row.GetGuid(0),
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
}
