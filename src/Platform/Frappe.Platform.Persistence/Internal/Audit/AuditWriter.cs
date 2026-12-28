using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Frappe.Platform.Application.Abstractions.Auditing;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Persistence.Internal.Messaging;
using Frappe.Platform.Persistence.Internal.Personal;
using Frappe.Platform.Triggers;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NpgsqlTypes;

namespace Frappe.Platform.Persistence.Internal.Audit;

/// <summary>
/// Makes the entries of the audit. The one of a unit of work is added to the statements that end it: the change and its
/// entry are committed together, or neither is.
/// </summary>
internal sealed class AuditWriter(PersonalDataProtector protector, TimeProvider time)
{
    /// <summary>What the audit calls a tenant somebody named and is no member of.</summary>
    public const string NamedTenantType = "platform.tenant";

    private const int SaltSize = 16;

    private const string InsertEntry = $"""
        INSERT INTO {PlatformSchema.Name}.{AuditSchema.Entries}
          (stream, occurred_at, id, kind, result, tenant_id, module, action, operation_id, correlation_id, session_id,
           actor_type, actor_id, initiator_type, initiator_id, actor_name, actor_name_salt, actor_name_proof,
           reason, reason_salt, reason_proof, address_proof, device_proof, repeated)
        VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14, $15, $16, $17, $18, $19, $20, $21, $22,
          $23, $24)
        """;

    // One statement for all of them: an operation may touch thousands of things.
    private const string InsertTargets = $"""
        INSERT INTO {PlatformSchema.Name}.{AuditSchema.Targets}
          (stream, occurred_at, entry_id, ordinal, tenant_id, type, id, name, change, fields, content_salt, content_proof)
        SELECT $1, $2, $3, ordinal - 1, $4, type, id, name, change, fields, content_salt, {AuditSchema.ContentProof}
        FROM (
          SELECT type, id, name, change, fields::jsonb AS fields, content_salt, ordinal
          FROM unnest($5::text[], $6::text[], $7::text[], $8::text[], $9::text[], $10::bytea[])
            WITH ORDINALITY AS given (type, id, name, change, fields, content_salt, ordinal)
        ) AS target
        """;

    private const string InsertOrigins = $"""
        INSERT INTO {PlatformSchema.Name}.{AuditSchema.Origins} (part, occurred_at, entry_id, tenant_id, value, salt)
        SELECT part, $1, $2, $3, value, salt FROM unnest($4::text[], $5::text[], $6::bytea[]) AS origin (part, value, salt)
        """;

    /// <summary>The entry of what the scope has touched; <see langword="null"/> when it touched nothing.</summary>
    public AuditEntry? Compose(IServiceProvider scope, TenantId? tenant)
    {
        var targets = scope.GetRequiredService<AuditTrail>().Take();
        if (targets.Count == 0)
            return null;

        var trigger = scope.GetRequiredService<ITriggerContext>();
        var principal = scope.GetRequiredService<ICurrentPrincipal>();
        var now = time.GetUtcNow();
        var id = Guid.CreateVersion7(now);
        var actor = principal.Actor;
        var isOfSession = trigger.Message?.GetCustomAttribute<AuditedAttribute>()?.Kind == AuditKind.Session;
        return new()
        {
            Id = id,
            At = now,
            Stream = isOfSession ? AuditEntry.AccessStream : AuditEntry.ActivityStream,
            Kind = isOfSession ? AuditEntry.SessionKind : AuditEntry.ChangeKind,
            Result = AuditEntry.Success,
            TenantId = tenant,
            Module = trigger.ModuleName ?? PlatformSchema.Name,
            Action = AuditActions.NameOf(trigger.ModuleName, trigger.Message ?? typeof(AuditWriter)),
            OperationId = trigger.OperationId ?? id,
            CorrelationId = trigger.CorrelationId ?? Activity.Current?.TraceId.ToHexString(),
            SessionId = principal.SessionId,
            Actor = actor,
            Initiator = trigger.Initiator == actor.Reference ? null : trigger.Initiator,
            Reason = trigger.Reason,
            Source = trigger.Source,
            Targets = [.. targets, .. Untouched(targets, SubjectsOf(trigger.ModuleName, trigger.Subjects))],
        };
    }

    /// <summary>The entry of something no unit of work leaves.</summary>
    public AuditEntry Compose(AuditNotice notice)
    {
        var now = time.GetUtcNow();
        var module = notice.Descriptor.Module;
        var (stream, kind, result) = notice.Kind switch
        {
            AuditNoticeKind.Read => (AuditEntry.ActivityStream, AuditEntry.ReadKind, AuditEntry.Success),
            AuditNoticeKind.Denied => (AuditEntry.AccessStream, AuditEntry.DeniedKind, AuditEntry.Denied),
            _ => (AuditEntry.AccessStream, AuditEntry.SessionKind, AuditEntry.Failure),
        };
        return new()
        {
            Id = Guid.CreateVersion7(now),
            At = now,
            Stream = stream,
            Kind = kind,
            Result = result,
            TenantId = notice.TenantId,
            Module = module ?? PlatformSchema.Name,
            Action = AuditActions.NameOf(module, notice.Descriptor.Message),
            OperationId = notice.OperationId,
            CorrelationId = notice.CorrelationId ?? Activity.Current?.TraceId.ToHexString(),
            SessionId = notice.SessionId,
            Actor = notice.Actor,
            Initiator = notice.Initiator == notice.Actor.Reference ? null : notice.Initiator,
            Reason = notice.Reason,
            Source = notice.Source,
            Targets = notice.NamedTenant is { } named
                ? [new(NamedTenantType, named.Value.ToString("D"), Name: null, Change: null, Fields: null)]
                : [.. SubjectsOf(module, notice.Subjects)],
        };
    }

    public void Add(NpgsqlBatch batch, AuditEntry entry)
    {
        var name = Protect(entry, AuditSchema.Entries, "actor_name", entry.Actor.Name);
        var reason = Protect(entry, AuditSchema.Entries, "reason", entry.Reason);
        var address = Protect(entry, AuditSchema.Origins, "address", entry.Source?.Address);
        var device = Protect(entry, AuditSchema.Origins, "device", entry.Source?.Device);
        var insert = new NpgsqlBatchCommand(InsertEntry);
        foreach (
            var parameter in (NpgsqlParameter[])
                [
                    Text(entry.Stream),
                    new() { Value = entry.At },
                    new() { Value = entry.Id },
                    Text(entry.Kind),
                    Text(entry.Result),
                    Sql.Tenant(entry.TenantId),
                    Text(entry.Module),
                    Text(entry.Action),
                    new() { Value = entry.OperationId },
                    Text(entry.CorrelationId),
                    Text(entry.SessionId),
                    Text(entry.Actor.Type),
                    Text(entry.Actor.Id),
                    Text(entry.Initiator?.Type),
                    Text(entry.Initiator?.Id),
                    Text(name?.Stored),
                    Bytes(name?.Salt),
                    Bytes(name?.Proof),
                    Text(reason?.Stored),
                    Bytes(reason?.Salt),
                    Bytes(reason?.Proof),
                    Bytes(address?.Proof),
                    Bytes(device?.Proof),
                    new() { Value = entry.Repeated },
                ]
        )
            insert.Parameters.Add(parameter);

        batch.BatchCommands.Add(insert);
        if (entry.Targets.Count > 0)
            batch.BatchCommands.Add(TargetsOf(entry));

        var origins = new[] { ("address", address), ("device", device) }
            .Where(origin => origin.Item2 is not null)
            .Select(origin => (Part: origin.Item1, origin.Item2!.Value.Stored, origin.Item2.Value.Salt))
            .ToArray();
        if (origins.Length > 0)
            batch.BatchCommands.Add(OriginsOf(entry, origins));
    }

    /// <summary>What a handler named and nothing changed: what changed is there already.</summary>
    private static IEnumerable<AuditTarget> Untouched(
        IReadOnlyList<AuditTarget> touched,
        IEnumerable<AuditTarget> named
    ) =>
        named.Where(one =>
            !touched.Any(target =>
                string.Equals(target.Type, one.Type, StringComparison.Ordinal)
                && string.Equals(target.Id, one.Id, StringComparison.Ordinal)
            )
        );

    private static IEnumerable<AuditTarget> SubjectsOf(string? module, IReadOnlyList<AuditSubject> subjects) =>
        subjects.Select(subject => new AuditTarget(
            AuditActions.TypeNameOf(module, subject.Kind),
            subject.Id,
            Name: null,
            Change: null,
            Fields: null
        ));

    private static NpgsqlBatchCommand OriginsOf(AuditEntry entry, (string Part, string Stored, byte[] Salt)[] origins)
    {
        var insert = new NpgsqlBatchCommand(InsertOrigins);
        foreach (
            var parameter in (NpgsqlParameter[])
                [
                    new() { Value = entry.At },
                    new() { Value = entry.Id },
                    Sql.Tenant(entry.TenantId),
                    new() { Value = origins.Select(origin => origin.Part).ToArray() },
                    new() { Value = origins.Select(origin => origin.Stored).ToArray() },
                    new() { Value = origins.Select(origin => origin.Salt).ToArray() },
                ]
        )
            insert.Parameters.Add(parameter);

        return insert;
    }

    private static NpgsqlBatchCommand TargetsOf(AuditEntry entry)
    {
        var insert = new NpgsqlBatchCommand(InsertTargets);
        foreach (
            var parameter in (NpgsqlParameter[])
                [
                    Text(entry.Stream),
                    new() { Value = entry.At },
                    new() { Value = entry.Id },
                    Sql.Tenant(entry.TenantId),
                    new() { Value = entry.Targets.Select(target => target.Type).ToArray() },
                    new() { Value = entry.Targets.Select(target => target.Id).ToArray() },
                    new() { Value = entry.Targets.Select(target => target.Name).ToArray() },
                    new() { Value = entry.Targets.Select(target => target.Change).ToArray() },
                    new() { Value = entry.Targets.Select(target => target.Fields).ToArray() },
                    new() { Value = entry.Targets.Select(SaltOf).ToArray() },
                ]
        )
            insert.Parameters.Add(parameter);

        return insert;
    }

    /// <summary>None for one that says nothing: there is nothing to prove, nor to empty.</summary>
    private static byte[]? SaltOf(AuditTarget target) =>
        target.Name is null && target.Fields is null ? null : RandomNumberGenerator.GetBytes(SaltSize);

    private static NpgsqlParameter Text(string? value) =>
        new() { Value = (object?)value ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Text };

    private static NpgsqlParameter Bytes(byte[]? value) =>
        new() { Value = (object?)value ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Bytea };

    /// <summary>
    /// What is personal is encrypted, and proved by a digest that may outlive it. The salt goes with the text: without it
    /// nobody can try names until one gives the same digest.
    /// </summary>
    private (string Stored, byte[] Salt, byte[] Proof)? Protect(
        AuditEntry entry,
        string table,
        string column,
        string? text
    )
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        return (
            protector.Protect(
                entry.TenantId?.Value ?? PersonalDataProtector.NoTenant,
                new($"{PlatformSchema.Name}.{table}", column, entry.Id.ToString("D")),
                text
            ),
            salt,
            SHA256.HashData([.. salt, .. Encoding.UTF8.GetBytes(text)])
        );
    }
}
