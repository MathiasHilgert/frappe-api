using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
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
/// Makes the entry of a unit of work and adds it to the statements that end it: the change and its entry are committed
/// together, or neither is.
/// </summary>
internal sealed class AuditWriter(PersonalDataProtector protector, TimeProvider time)
{
    private const int SaltSize = 16;

    private const string InsertEntry = $"""
        INSERT INTO {PlatformSchema.Name}.{AuditSchema.Entries}
          (stream, occurred_at, id, kind, result, tenant_id, module, action, operation_id, correlation_id, session_id,
           actor_type, actor_id, initiator_type, initiator_id, actor_name, actor_name_salt, actor_name_proof,
           reason, reason_salt, reason_proof)
        VALUES ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10, $11, $12, $13, $14, $15, $16, $17, $18, $19, $20, $21)
        """;

    // One statement for all of them: an operation may touch thousands of things.
    private const string InsertTargets = $"""
        INSERT INTO {PlatformSchema.Name}.{AuditSchema.Targets}
          (stream, occurred_at, entry_id, ordinal, tenant_id, type, id, name, change, fields)
        SELECT $1, $2, $3, ordinal - 1, $4, type, id, name, change, fields::jsonb
        FROM unnest($5::text[], $6::text[], $7::text[], $8::text[], $9::text[])
          WITH ORDINALITY AS target (type, id, name, change, fields, ordinal)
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
        return new()
        {
            Id = id,
            At = now,
            Stream = AuditEntry.ActivityStream,
            Kind = AuditEntry.ChangeKind,
            Result = AuditEntry.Success,
            TenantId = tenant,
            Module = trigger.ModuleName ?? "platform",
            Action = AuditActions.NameOf(trigger.ModuleName, trigger.Message ?? typeof(AuditWriter)),
            OperationId = trigger.OperationId ?? id,
            CorrelationId = trigger.CorrelationId ?? Activity.Current?.TraceId.ToHexString(),
            SessionId = principal.SessionId,
            Actor = actor,
            Initiator = trigger.Initiator == actor.Reference ? null : trigger.Initiator,
            Reason = trigger.Reason,
            Targets = targets,
        };
    }

    public void Add(NpgsqlBatch batch, AuditEntry entry)
    {
        var name = Protect(entry, "actor_name", entry.Actor.Name);
        var reason = Protect(entry, "reason", entry.Reason);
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
                ]
        )
            insert.Parameters.Add(parameter);

        batch.BatchCommands.Add(insert);
        batch.BatchCommands.Add(TargetsOf(entry));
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
                ]
        )
            insert.Parameters.Add(parameter);

        return insert;
    }

    private static NpgsqlParameter Text(string? value) =>
        new() { Value = (object?)value ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Text };

    private static NpgsqlParameter Bytes(byte[]? value) =>
        new() { Value = (object?)value ?? DBNull.Value, NpgsqlDbType = NpgsqlDbType.Bytea };

    /// <summary>
    /// What is personal is encrypted, and proved by a digest that may outlive it. The salt goes with the text: without it
    /// nobody can try names until one gives the same digest.
    /// </summary>
    private (string Stored, byte[] Salt, byte[] Proof)? Protect(AuditEntry entry, string column, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        return (
            protector.Protect(
                entry.TenantId?.Value ?? PersonalDataProtector.NoTenant,
                new($"{PlatformSchema.Name}.{AuditSchema.Entries}", column, entry.Id.ToString("D")),
                text
            ),
            salt,
            SHA256.HashData([.. salt, .. Encoding.UTF8.GetBytes(text)])
        );
    }
}
