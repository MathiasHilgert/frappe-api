using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal.Personal;
using Frappe.Platform.Triggers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>
/// Completes every save: stamps the tenant on new rows, encrypts personal values, increments the version of
/// each changed aggregate once and fills the audit columns.
/// </summary>
internal sealed class ModuleSaveInterceptor : SaveChangesInterceptor
{
    private const string SystemActor = "system";
    private const string AnonymousActor = "anonymous";

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Prepare((ModuleDbContext)eventData.Context!);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        Prepare((ModuleDbContext)eventData.Context!);
        return ValueTask.FromResult(result);
    }

    private static void Prepare(ModuleDbContext context)
    {
        context.ChangeTracker.DetectChanges();
        var entries = context.ChangeTracker.Entries().ToList();

        StampTenant(context, entries);
        ProtectPersonalData(context, entries);

        var now = (context.Services?.GetService<TimeProvider>() ?? TimeProvider.System).GetUtcNow();
        // With no scope there is no caller: the Migrator, which creates the context itself, is loading reference data.
        var actor = context.Services is null ? SystemActor : ActorOf(context.Principal);
        var expected = context.Services?.GetService<ITriggerContext>()?.ExpectedVersion;
        foreach (var root in ChangedRoots(entries))
        {
            // The caller named the version it means to change: an aggregate at another version is left alone.
            if (
                expected is { } version
                && root.State != EntityState.Added
                && (long)root.Property(nameof(IAggregateRoot.Version)).OriginalValue! != version
            )
                throw new VersionMismatchException();

            IncrementVersion(root);
            Audit(root, now, actor);
        }
    }

    private static void StampTenant(ModuleDbContext context, List<EntityEntry> entries)
    {
        var added = entries.Where(entry =>
            entry.State == EntityState.Added && entry.Metadata.GetGlobalAccess() is null
        );
        foreach (var entry in added)
        {
            var tenant = context.CurrentTenantId;
            if (tenant == Guid.Empty)
            {
                throw new InvalidOperationException(
                    $"{entry.Metadata.ClrType.Name} cannot be saved: the unit of work has no tenant."
                );
            }

            entry.Property(ShadowProperties.TenantId).CurrentValue = tenant;
        }
    }

    private static void ProtectPersonalData(ModuleDbContext context, List<EntityEntry> entries)
    {
        foreach (var entry in entries.Where(entry => entry.State is not (EntityState.Deleted or EntityState.Detached)))
        {
            var personal = PersonalProperty.Of(entry.Metadata.ClrType);
            if (personal.Count == 0)
                continue;

            var protector = context.Services!.GetRequiredService<PersonalDataProtector>();
            var tenant = (Guid)entry.Property(ShadowProperties.TenantId).CurrentValue!;
            foreach (var property in personal)
                Protect(entry, property, protector, tenant);
        }
    }

    /// <summary>Re-encrypts only when the value changed: every encryption uses a new nonce, so the row would always look modified.</summary>
    private static void Protect(
        EntityEntry entry,
        PersonalProperty property,
        PersonalDataProtector protector,
        Guid tenant
    )
    {
        var stored = entry.Property(ShadowProperties.Protected(property.Name));
        var lookup = entry.Metadata.FindProperty(ShadowProperties.Lookup(property.Name)) is null
            ? null
            : entry.Property(ShadowProperties.Lookup(property.Name));
        var plaintext = property.Read(entry.Entity);
        var location = PersonalLocations.Of(entry.Metadata, property.Name, key =>
            entry.Property(key.Name).CurrentValue
        );

        if (plaintext is null)
        {
            if (stored.CurrentValue is not null)
            {
                stored.CurrentValue = null;
                lookup?.CurrentValue = null;
            }

            return;
        }

        if (
            stored.CurrentValue is string current
            && string.Equals(protector.Unprotect(tenant, location, current), plaintext, StringComparison.Ordinal)
        )
            return;

        stored.CurrentValue = protector.Protect(tenant, location, plaintext);
        lookup?.CurrentValue = protector.Hash(tenant, plaintext);
    }

    /// <summary>The aggregate roots with a change anywhere in their graph: a changed child counts as its root.</summary>
    private static List<EntityEntry> ChangedRoots(List<EntityEntry> entries)
    {
        HashSet<object> seen = new(ReferenceEqualityComparer.Instance);
        List<EntityEntry> roots = [];
        foreach (
            var entry in entries.Where(entry =>
                entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
            )
        )
        {
            var root = RootOf(entry, entries);
            if (root is { Entity: IAggregateRoot, State: not EntityState.Deleted } && seen.Add(root.Entity))
                roots.Add(root);
        }

        return roots;
    }

    /// <summary>Walks the ownership chain of an entry up to the entity that owns it.</summary>
    private static EntityEntry? RootOf(EntityEntry entry, List<EntityEntry> entries)
    {
        var current = entry;
        while (current.Metadata.FindOwnership() is { } ownership)
        {
            var owner = entries.Find(candidate =>
                candidate.Metadata == ownership.PrincipalEntityType
                && ownership
                    .Properties.Zip(ownership.PrincipalKey.Properties)
                    .All(pair =>
                        Equals(
                            current.Property(pair.First.Name).CurrentValue,
                            candidate.Property(pair.Second.Name).CurrentValue
                        )
                    )
            );
            if (owner is null)
                return null;

            current = owner;
        }

        return current;
    }

    private static void IncrementVersion(EntityEntry root)
    {
        var version = root.Property(nameof(IAggregateRoot.Version));
        version.CurrentValue = root.State == EntityState.Added ? 1L : (long)version.OriginalValue! + 1;
    }

    private static void Audit(EntityEntry root, DateTimeOffset now, string actor)
    {
        if (root.State == EntityState.Added)
        {
            root.Property(ShadowProperties.CreatedAt).CurrentValue = now;
            root.Property(ShadowProperties.CreatedBy).CurrentValue = actor;
        }

        root.Property(ShadowProperties.ModifiedAt).CurrentValue = now;
        root.Property(ShadowProperties.ModifiedBy).CurrentValue = actor;
    }

    private static string ActorOf(ICurrentPrincipal? principal) =>
        principal switch
        {
            { Kind: PrincipalKind.User, SubjectId: { } subject } => subject,
            { Kind: PrincipalKind.System } => SystemActor,
            _ => AnonymousActor,
        };
}
