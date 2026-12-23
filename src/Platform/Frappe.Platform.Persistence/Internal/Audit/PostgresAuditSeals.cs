using System.Globalization;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Persistence.Internal.Personal;
using Frappe.Platform.Primitives;
using Npgsql;

namespace Frappe.Platform.Persistence.Internal.Audit;

internal sealed class PostgresAuditSeals(
    AuditorConnections connections,
    AuditSigner signer,
    PersonalDataProtector protector,
    TimeProvider time
) : IAuditSeals
{
    // Two of them at once would make two with one number, and the second would only find out at the end.
    private const string Alone = "SELECT pg_advisory_xact_lock(hashtextextended('platform.audit_seals', 0))";

    private const string SelectBounds = """
        SELECT pg_snapshot_xmin(pg_current_snapshot())::text, pg_snapshot_xmax(pg_current_snapshot())::text,
          (SELECT system_identifier::text FROM pg_control_system())
        """;

    private const string SelectLast = "SELECT run, text, signature FROM platform.audit_seals ORDER BY run DESC LIMIT 1";

    private const string SelectFrom =
        "SELECT run, text, signature FROM platform.audit_seals WHERE run >= $1 ORDER BY run LIMIT $2";

    private const string Insert = "INSERT INTO platform.audit_seals (run, text, signature) VALUES ($1, $2, $3)";

    private const string SelectBefore =
        "SELECT run, text, signature FROM platform.audit_seals WHERE run < $1 ORDER BY run DESC LIMIT 2000";

    // Row-level security leaves out what it does not let see and says nothing. A view in the place of a table does too.
    private const string SelectHidden = """
        SELECT count(*)
        FROM unnest($1::text[]) AS name
        LEFT JOIN pg_class AS store ON store.oid = to_regclass('platform.' || name)
        WHERE store.relkind IS DISTINCT FROM 'p'
           OR (
               store.relrowsecurity
               AND (
                   SELECT count(*) FILTER (WHERE policy.polpermissive AND pg_get_expr(policy.polqual, policy.polrelid) = 'true') = 0
                       OR count(*) FILTER (WHERE NOT policy.polpermissive) > 0
                   FROM pg_policy AS policy
                   WHERE policy.polrelid = store.oid AND policy.polcmd IN ('r', '*')
                     AND EXISTS (SELECT FROM unnest(policy.polroles) AS role WHERE role = 0 OR pg_has_role(role, 'USAGE'))
               )
           )
        """;

    private const string SelectUnsealed = """
        SELECT count(*) FILTER (WHERE position >= pg_snapshot_xmax(pg_current_snapshot())),
          count(*) FILTER (WHERE occurred_at < $2)
        FROM platform.audit_entries WHERE position >= $1::text::xid8
        """;

    private static readonly TimeSpan?[] ClocksAhead =
    [
        SealInspection.Early,
        TimeSpan.FromMinutes(1),
        TimeSpan.FromSeconds(1),
        TimeSpan.Zero,
    ];

    public string PublicKey => signer.PublicKey;

    public bool IsSigned(AuditSeal seal)
    {
        ArgumentNullException.ThrowIfNull(seal);
        return TextOf(seal) is not null;
    }

    public string SignErasure(Guid erasure, ActorReference actor) => signer.Sign(TextOf(erasure, actor));

    public bool IsErasureSigned(Guid erasure, ActorReference actor, string signature) =>
        signer.IsSigned(TextOf(erasure, actor), signature);

    public Task<Result<AuditSeal>> SealAsync(
        IReadOnlyDictionary<AuditBranch, DateTimeOffset> keptSince,
        CancellationToken cancellationToken
    ) =>
        AddAsync(
            (last, bounds) =>
            {
                if (last is not null && HasGoneBack(last, bounds))
                    return PersistenceErrors.AuditChainWentBack;

                return new SealText
                {
                    Run = (last?.Run ?? 0) + 1,
                    StartedAgain = null,
                    Database = bounds.Database,
                    From = last?.To ?? 0,
                    To = bounds.Oldest,
                    Next = bounds.Next,
                    SealedAt = time.GetUtcNow(),
                    Reaches = null,
                    Previous = null,
                    KeptSince = keptSince,
                    Parts = [],
                };
            },
            cancellationToken
        );

    public async Task<Result> CanStartAgainAsync(long after, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var last = await FindLastAsync(connection, transaction, cancellationToken);
        if (last is not null && TextOf(last) is null)
            return PersistenceErrors.AuditSealUnreadable;

        var bounds = await BoundsAsync(connection, transaction, cancellationToken);
        var reason = WhyNotAgain(last is null ? null : TextOf(last), bounds, after);
        return reason is null ? Result.Success : reason;
    }

    public Task<Result<AuditSeal>> StartAgainAsync(
        long after,
        int broken,
        IReadOnlyDictionary<AuditBranch, DateTimeOffset> keptSince,
        CancellationToken cancellationToken
    ) =>
        AddAsync(
            (last, bounds) =>
            {
                if (WhyNotAgain(last, bounds, after) is { } reason)
                    return reason;

                // What somebody is still writing would be in no seal.
                if (bounds.Oldest != bounds.Next)
                    return PersistenceErrors.AuditInUse;

                var before = last?.Run ?? 0;
                return new SealText
                {
                    Run = Math.Max(before, after) + 1,
                    StartedAgain = new(Math.Max(0, after - before), broken),
                    Database = bounds.Database,
                    From = 0,
                    To = bounds.Next,
                    Next = bounds.Next,
                    SealedAt = time.GetUtcNow(),
                    Reaches = null,
                    Previous = null,
                    KeptSince = keptSince,
                    Parts = [],
                };
            },
            cancellationToken
        );

    public async Task<IReadOnlyList<AuditSeal>> ListAsync(long from, int take, CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(SelectFrom, connection);
        command.Parameters.Add(new() { Value = from });
        command.Parameters.Add(new() { Value = take });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        List<AuditSeal> seals = [];
        while (await reader.ReadAsync(cancellationToken))
            seals.Add(SealOf(reader));

        return seals;
    }

    public async Task<long> LastAsync(CancellationToken cancellationToken)
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT coalesce(max(run), 0) FROM platform.audit_seals",
            connection
        );
        return (long)(await command.ExecuteScalarAsync(cancellationToken))!;
    }

    public async Task<AuditSealCheck> VerifyAsync(
        long run,
        AuditAbsences absences,
        AuditSeal? newest,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(absences);
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        var seal = await FindFromAsync(connection, transaction, run, cancellationToken);
        if (seal?.Run != run)
        {
            // The ones a database lost when it was taken back keep their numbers: the first after them says so.
            return seal is not null && TextOf(seal) is { StartedAgain: not null }
                ? new([], IsCompared: false, [])
                : Only(run, AuditSealProblemKind.Missing, "There is no seal with this number.");
        }

        if (TextOf(seal) is not { } text)
            return Only(run, AuditSealProblemKind.Signature, "It is not signed with this key, or it was changed.");

        List<AuditSealProblem> problems = [];
        var before = await FindBeforeAsync(connection, transaction, run, cancellationToken);
        if (!string.Equals(before?.Signature, text.Previous, StringComparison.Ordinal))
            problems.Add(new(run, AuditSealProblemKind.Chain, "It does not follow from the one before."));

        if (text.StartedAgain is { Broken: > 0 } again)
        {
            problems.Add(BrokenBefore(run, again));
        }

        var last = await LastTextAsync(connection, transaction, cancellationToken) ?? text;
        var database = (await BoundsAsync(connection, transaction, cancellationToken)).Database;
        var isRestored = !string.Equals(last.Database, database, StringComparison.Ordinal);
        if (isRestored && last.Run == run)
        {
            problems.Add(
                new(run, AuditSealProblemKind.Restored, "The database was restored, and nobody ran start-audit-again.")
            );
        }

        // It speaks of transactions of a database that is no more, and whoever started again gave their numbers to others. That
        // seal covers all of it, and says how it was then.
        if (!string.Equals(text.Database, last.Database, StringComparison.Ordinal))
            return new(problems, IsCompared: false, []);

        var found = await CompareAsync(
            connection,
            transaction,
            text,
            last,
            isRestored ? NewestOf(newest, last) : null,
            absences,
            cancellationToken
        );
        return found with { Problems = [.. problems, .. found.Problems] };
    }

    public async Task<AuditSealCheck> VerifyLostAsync(
        AuditSeal seal,
        AuditAbsences absences,
        AuditSeal newest,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(seal);
        ArgumentNullException.ThrowIfNull(absences);
        if (TextOf(seal) is not { } text)
            return Only(seal.Run, AuditSealProblemKind.Signature, "It is not signed with this key, or it was changed.");

        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        // What was written since the database was taken back has numbers this seal covers, and is not of it.
        var found = await CompareAsync(
            connection,
            transaction,
            text,
            text,
            NewestOf(newest, text),
            absences,
            cancellationToken
        );
        // Whoever starts again keeps what somebody who did before had found.
        if (text.StartedAgain is not { Broken: > 0 } again)
            return found;

        return found with
        {
            Problems = [BrokenBefore(seal.Run, again), .. found.Problems],
        };
    }

    public async Task<IReadOnlyList<AuditSealProblem>> InspectAsync(
        AuditSeal? newest,
        CancellationToken cancellationToken
    )
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        // The database may have none left, and a copy says as much as any of them.
        var last = (newest is null ? null : TextOf(newest))
            ?? await LastTextAsync(connection, transaction, cancellationToken);
        var run = last?.Run ?? 0;
        List<AuditSealProblem> problems = [];
        await using (var command = new NpgsqlCommand(SelectHidden, connection, transaction))
        {
            command.Parameters.Add(new() { Value = AuditSchema.Tables.ToArray() });
            if ((long)(await command.ExecuteScalarAsync(cancellationToken))! > 0)
                problems.Add(
                    new(run, AuditSealProblemKind.Hidden, "Somebody changed what this may see: run the Migrator.")
                );
        }

        if (last is null)
            return problems;

        var bounds = await BoundsAsync(connection, transaction, cancellationToken);
        await using var unsealed = new NpgsqlCommand(SelectUnsealed, connection, transaction);
        unsealed.Parameters.Add(new() { Value = last.Next.ToString(CultureInfo.InvariantCulture) });
        unsealed.Parameters.Add(new() { Value = (last.SealedAt - SealInspection.Late).UtcDateTime });
        await using var reader = await unsealed.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        // What a dump brought is like this until somebody starts again.
        if (reader.GetInt64(0) is > 0 and var unreachable && !HasGoneBack(last, bounds))
        {
            var detail = $"{unreachable} entries say a transaction there has not been: no seal would have them.";
            problems.Add(new(run, AuditSealProblemKind.Unsealed, detail));
        }

        if (reader.GetInt64(1) is > 0 and var old)
        {
            var detail = $"{old} entries written after the last seal say a day of long before.";
            problems.Add(new(run, AuditSealProblemKind.Dated, detail));
        }

        return problems;
    }

    // It is no JSON, so nobody can give the signature of an erasure to a seal, nor the other way round.
    private static string TextOf(Guid erasure, ActorReference actor)
    {
        ArgumentNullException.ThrowIfNull(actor);
        return $"erasure\n{erasure:D}\n{actor.Type}\n{actor.Id}";
    }

    private static AuditSealProblem BrokenBefore(long run, SealRestart again) =>
        new(
            run,
            AuditSealProblemKind.Before,
            $"{again.Broken} seals of before did not hold when it was made, and {again.Lost} were only outside."
        );

    private static AuditSealCheck Only(long run, AuditSealProblemKind kind, string detail) =>
        new([new(run, kind, detail)], IsCompared: false, []);

    /// <summary>Why nobody has to start again; none when somebody has.</summary>
    private static Error? WhyNotAgain(SealText? last, Bounds bounds, long after)
    {
        var isAnother = last is not null && HasGoneBack(last, bounds);
        var isBehind = after > (last?.Run ?? 0);
        return isAnother || isBehind ? null : PersistenceErrors.AuditChainIsWhole;
    }

    /// <summary>The one with this number, or the first after it.</summary>
    private static async Task<AuditSeal?> FindFromAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long run,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(SelectFrom, connection, transaction);
        command.Parameters.Add(new() { Value = run });
        command.Parameters.Add(new() { Value = 1 });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? SealOf(reader) : null;
    }

    private static async Task<AuditSeal?> FindBeforeAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long run,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(
            "SELECT run, text, signature FROM platform.audit_seals WHERE run < $1 ORDER BY run DESC LIMIT 1",
            connection,
            transaction
        );
        command.Parameters.Add(new() { Value = run });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? SealOf(reader) : null;
    }

    private static async Task<AuditSeal?> FindLastAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(SelectLast, connection, transaction);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? SealOf(reader) : null;
    }

    private static Dictionary<AuditBranch, DateTimeOffset> Latest(
        IReadOnlyDictionary<AuditBranch, DateTimeOffset> one,
        IReadOnlyDictionary<AuditBranch, DateTimeOffset>? other
    ) =>
        one.ToDictionary(
            kept => kept.Key,
            kept => other is not null && other.TryGetValue(kept.Key, out var at) && at > kept.Value ? at : kept.Value
        );

    /// <summary>Whether its transactions are not the ones the last seal speaks of.</summary>
    private static bool HasGoneBack(SealText last, Bounds bounds) =>
        bounds.Oldest < last.To || !string.Equals(bounds.Database, last.Database, StringComparison.Ordinal);

    private static AuditSeal SealOf(NpgsqlDataReader reader)
    {
        var text = SealText.Read(reader.GetString(1));
        return new(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.GetString(2),
            text?.Reaches,
            IsRestart: text?.StartedAgain is not null
        );
    }

    private static async Task ExecuteAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(Alone, connection, transaction);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<Bounds> BoundsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(SelectBounds, connection, transaction);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return new(
            ulong.Parse(reader.GetString(0), CultureInfo.InvariantCulture),
            ulong.Parse(reader.GetString(1), CultureInfo.InvariantCulture),
            reader.GetString(2)
        );
    }

    /// <summary>
    /// What a dump brought says transactions this database has not reached yet: they would be sealed again, one by one, when it
    /// does. They go to where the first seal finds them all.
    /// </summary>
    private static async Task BringBackAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        ulong next,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(
            "SELECT platform.audit_bring_back($1::text::xid8)",
            connection,
            transaction
        );
        command.CommandTimeout = 0;
        command.Parameters.Add(new() { Value = next.ToString(CultureInfo.InvariantCulture) });
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>What a seal says; none when nobody signed that, or it was given the number of another.</summary>
    private SealText? TextOf(AuditSeal seal) =>
        signer.IsSigned(seal.Text, seal.Signature) && SealText.Read(seal.Text) is { } text && text.Run == seal.Run
            ? text
            : null;

    /// <summary>The last one that is known, here or outside.</summary>
    private SealText NewestOf(AuditSeal? outside, SealText here) =>
        (outside is null ? null : TextOf(outside)) is { } text && text.Run > here.Run ? text : here;

    private async Task<SealText?> LastTextAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        CancellationToken cancellationToken
    ) => await FindLastAsync(connection, transaction, cancellationToken) is { } last ? TextOf(last) : null;

    /// <summary>Reads what a seal covers and compares it.</summary>
    /// <param name="connection">Of the auditor.</param>
    /// <param name="transaction">The one it is read in.</param>
    /// <param name="text">What the seal says.</param>
    /// <param name="last">What the last one says.</param>
    /// <param name="newest">
    /// The last seal there is of the database before, when this one was restored: the numbers of its transactions were given
    /// again, to others. None when they were not.
    /// </param>
    /// <param name="absences">What may be missing.</param>
    /// <param name="cancellationToken">Cancels it.</param>
    private async Task<AuditSealCheck> CompareAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        SealText text,
        SealText last,
        SealText? newest,
        AuditAbsences absences,
        CancellationToken cancellationToken
    )
    {
        var allowed = absences with { KeptSince = Latest(absences.KeptSince, last.KeptSince) };
        var boundaries = await BoundariesAsync(connection, transaction, text, cancellationToken);
        AuditSealCheck? found = null;
        // What was written since then says a later moment than the last of them. A clock may have been ahead when it was sealed, and nobody knows by
        // how much, so it holds when it does with any of them.
        foreach (var ahead in newest is null ? [null] : ClocksAhead)
        {
            SealInspection inspection = new(text.Run, text.SealedAt, boundaries, allowed, protector);
            var parts = await SealReader.DigestAsync(
                connection,
                transaction,
                text,
                newest?.SealedAt + ahead,
                inspection.Look,
                cancellationToken
            );
            found = new(
                [.. inspection.Compare(text.Parts, parts), .. inspection.Problems],
                IsCompared: true,
                inspection.Erased
            );
            if (found.Problems.Count == 0)
                break;
        }

        return found!;
    }

    /// <summary>The seals before one that say when what it covers was written, the last first.</summary>
    private async Task<IReadOnlyList<SealBoundary>> BoundariesAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        SealText seal,
        CancellationToken cancellationToken
    )
    {
        await using var command = new NpgsqlCommand(SelectBefore, connection, transaction);
        command.Parameters.Add(new() { Value = seal.Run });
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        List<SealBoundary> boundaries = [];
        while (await reader.ReadAsync(cancellationToken))
        {
            // Another database counted other transactions.
            if (
                TextOf(SealOf(reader)) is not { } text
                || !string.Equals(text.Database, seal.Database, StringComparison.Ordinal)
            )
                break;

            boundaries.Add(new(text.Next, text.SealedAt));
            // Nothing it covers is of before this one. Whoever starts again covers everything, and the seals of before say
            // when the rest was.
            if (text.Next <= seal.From || seal.StartedAgain is not null)
                break;
        }

        return boundaries;
    }

    private async Task<Result<AuditSeal>> AddAsync(
        Func<SealText?, Bounds, Result<SealText>> decide,
        CancellationToken cancellationToken
    )
    {
        await using var connection = await connections.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await ExecuteAsync(connection, transaction, cancellationToken);
        var last = await FindLastAsync(connection, transaction, cancellationToken);
        // What it says goes on in the next one, which is signed: nobody but this may have written it.
        var lastText = last is null ? null : TextOf(last);
        if (last is not null && lastText is null)
            return PersistenceErrors.AuditSealUnreadable;

        // Read before the entries: what commits meanwhile is of a later transaction, and is left for the next.
        var decided = decide(lastText, await BoundsAsync(connection, transaction, cancellationToken));
        if (decided.IsFailure)
            return decided.Error;

        var text = decided.Value with
        {
            Previous = last?.Signature,
            KeptSince = Latest(decided.Value.KeptSince, lastText?.KeptSince),
        };
        if (text.StartedAgain is not null)
            await BringBackAsync(connection, transaction, text.To, cancellationToken);

        text = text with
        {
            Reaches =
                text.To == text.Next
                    ? text.SealedAt
                    : (await BoundariesAsync(connection, transaction, text, cancellationToken))
                        .FirstOrDefault(boundary => boundary.Next <= text.To)
                        ?.At,
            Parts = await SealReader.DigestAsync(
                connection,
                transaction,
                text,
                until: null,
                look: null,
                cancellationToken
            ),
        };
        var written = text.Write();
        AuditSeal seal = new(text.Run, written, signer.Sign(written), text.Reaches);
        await using (var insert = new NpgsqlCommand(Insert, connection, transaction))
        {
            insert.Parameters.Add(new() { Value = seal.Run });
            insert.Parameters.Add(new() { Value = seal.Text });
            insert.Parameters.Add(new() { Value = seal.Signature });
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return seal;
    }

    /// <summary>What of the database may still be written.</summary>
    /// <param name="Oldest">The oldest transaction that may still write. Everything before is committed or never will be.</param>
    /// <param name="Next">The next there will be.</param>
    /// <param name="Database">Which database it is.</param>
    private sealed record Bounds(ulong Oldest, ulong Next, string Database);
}
