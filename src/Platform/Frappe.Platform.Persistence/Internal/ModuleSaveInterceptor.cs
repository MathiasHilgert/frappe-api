using System.Reflection;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Domain;
using Frappe.Platform.Persistence.Internal.Audit;
using Frappe.Platform.Persistence.Internal.Personal;
using Frappe.Platform.Primitives;
using Frappe.Platform.Triggers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Persistence.Internal;

/// <summary>
/// Completes every save: stamps the tenant on new rows, encrypts personal values, increments the version of
/// each changed aggregate once, fills the audit columns and tells the audit what changed.
/// </summary>
internal sealed class ModuleSaveInterceptor : SaveChangesInterceptor
{
    private const string SystemActor = "system";
    private const string AnonymousActor = "anonymous";

    /// <summary>What a row every business reads says of a person who wrote it: that one did, and not which one.</summary>
    private const string UserActor = "user";

    /// <summary>
    /// Who a row says wrote it. A row every business reads never names a person: it says that one wrote it, and
    /// the audit keeps which one.
    /// </summary>
    public static string ActorOf(ICurrentPrincipal? principal, IReadOnlyEntityType root) =>
        principal switch
        {
            { Kind: PrincipalKind.User, SubjectId: not null } when root.IsReadByEveryone() => UserActor,
            { Kind: PrincipalKind.User, SubjectId: { } subject } => subject,
            { Kind: PrincipalKind.System } => SystemActor,
            _ => AnonymousActor,
        };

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

    /// <summary>Completes the entries, and tells the audit of this unit of work what they are about to change.</summary>
    private static void Prepare(ModuleDbContext context)
    {
        // Entries() would compare the entities once more.
        if (!context.IsCompared)
            context.ChangeTracker.DetectChanges();

        var entries = context
            .ChangeTracker.GetEntriesForState(added: true, modified: true, deleted: true, unchanged: true)
            .ToList();

        StampTenant(context, entries);
        ProtectPersonalData(context, entries);

        var now = (context.Services?.GetService<TimeProvider>() ?? KeptTime.Instance).GetUtcNow();
        var principal = context.Services is null ? null : context.Principal;
        var run = context.Services?.GetService<ITriggerContext>();
        var index = new EntryIndex(entries);
        var roots = ChangedRoots(entries, index);
        if (run?.ExpectedVersion is { } version)
            EnsureVersion(entries, roots, version, run.Message?.GetCustomAttribute<VersionOfAttribute>()?.Aggregate);

        // With no scope it is the Migrator, loading data somebody reviewed in a file: nobody did it.
        context.Services?.GetRequiredService<AuditTrail>().Add(AuditReader.Read(context.Schema, entries, index));
        foreach (var root in roots)
        {
            IncrementVersion(root);
            // With no scope there is no caller: the Migrator, which creates the context itself, is loading
            // reference data.
            var actor = context.Services is null ? SystemActor : ActorOf(principal, root.Metadata);
            Audit(root, now, actor);
        }
    }

    /// <summary>
    /// The caller named the version it means to change: an aggregate at another version is left alone, whether the
    /// change edits it or deletes it. A change that turns out to change nothing is judged by what was read for it: the
    /// caller's copy is as old. When the command says which aggregate the version is of, no other one is judged.
    /// </summary>
    private static void EnsureVersion(List<EntityEntry> entries, List<EntityEntry> roots, long version, Type? named)
    {
        if (named is not null)
        {
            var ofTheCaller = entries
                .Where(entry => entry.Metadata.ClrType == named && entry.State != EntityState.Added)
                .ToList();
            // Whatever else the work read is saved too, with nothing to save: the catalogue of another module.
            if (ofTheCaller.Count == 0 && roots.Count > 0)
                throw new InvalidOperationException($"The command names the version of {named.Name}, and reads none.");

            if (ofTheCaller.Exists(root => !IsAt(root, version)))
                throw new VersionMismatchException();

            return;
        }

        var deleted = entries.Where(entry => entry is { Entity: IAggregateRoot, State: EntityState.Deleted });
        List<EntityEntry> changed = [.. roots.Where(root => root.State != EntityState.Added), .. deleted];
        var read = entries.Where(entry => entry.Entity is IAggregateRoot).ToList();
        var stale =
            changed.Count > 0
                ? changed.Exists(root => !IsAt(root, version))
                : roots.Count == 0 && read.Count > 0 && !read.Exists(root => IsAt(root, version));
        if (stale)
            throw new VersionMismatchException();
    }

    private static bool IsAt(EntityEntry root, long version) =>
        (long)root.Property(nameof(IAggregateRoot.Version)).OriginalValue! == version;

    private static void StampTenant(ModuleDbContext context, List<EntityEntry> entries)
    {
        Guid? current = null;
        foreach (var entry in entries.Where(entry => entry.State == EntityState.Added))
        {
            if (!SavePlan.Of(entry.Metadata).IsOfTenant)
                continue;

            var tenant = current ??= context.CurrentTenantId;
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
        PersonalDataProtector? protector = null;
        foreach (var entry in entries.Where(entry => entry.State is not (EntityState.Deleted or EntityState.Detached)))
        {
            var plan = SavePlan.Of(entry.Metadata);
            if (plan.Personal.Count == 0)
                continue;

            protector ??= context.Services!.GetRequiredService<PersonalDataProtector>();
            var tenant = plan.IsOfTenant
                ? (Guid)entry.Property(ShadowProperties.TenantId).CurrentValue!
                : PersonalDataProtector.NoTenant;
            foreach (var personal in plan.Personal)
                Protect(entry, personal, context.Opened, protector, tenant);
        }
    }

    /// <summary>Re-encrypts only when the value changed: every encryption uses a new nonce, so the row would always look modified.</summary>
    private static void Protect(
        EntityEntry entry,
        ProtectedProperty personal,
        OpenedValues opened,
        PersonalDataProtector protector,
        Guid tenant
    )
    {
        var name = personal.Property.Name;
        var stored = entry.Property(personal.Stored);
        var lookup = personal.Lookup is null ? null : entry.Property(personal.Lookup);
        var plaintext = personal.Property.Read(entry.Entity);
        if (plaintext is null)
        {
            if (stored.CurrentValue is not null)
            {
                stored.CurrentValue = null;
                lookup?.CurrentValue = null;
            }

            return;
        }

        var current = (string?)stored.CurrentValue;
        if (current is not null && !IsMoved(entry) && opened.Gave(entry.Entity, name, current, plaintext))
            return;

        var location = PersonalLocations.Of(entry.Metadata, name, key => entry.Property(key.Name).CurrentValue);
        if (
            current is not null
            && string.Equals(protector.Unprotect(tenant, location, current), plaintext, StringComparison.Ordinal)
        )
            return;

        stored.CurrentValue = protector.Protect(tenant, location, plaintext);
        lookup?.CurrentValue = protector.Hash(tenant, plaintext);
    }

    /// <summary>
    /// Whether the row is another one than was loaded. A ciphertext opens only in its own, so it has to be opened there.
    /// EF Core lets nobody change the key of a row in any other state.
    /// </summary>
    private static bool IsMoved(EntityEntry entry) =>
        entry.State == EntityState.Added
        || (SavePlan.Of(entry.Metadata).IsOfTenant && entry.Property(ShadowProperties.TenantId).IsModified);

    /// <summary>The aggregate roots with a change anywhere in their graph: a changed child counts as its root.</summary>
    private static List<EntityEntry> ChangedRoots(List<EntityEntry> entries, EntryIndex index)
    {
        HashSet<object> seen = new(ReferenceEqualityComparer.Instance);
        List<EntityEntry> roots = [];
        foreach (
            var entry in entries.Where(entry =>
                entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
            )
        )
        {
            var root = RootOf(entry, index);
            if (root is { Entity: IAggregateRoot, State: not EntityState.Deleted } && seen.Add(root.Entity))
                roots.Add(root);
        }

        return roots;
    }

    /// <summary>Walks the ownership chain of an entry up to the entity that owns it.</summary>
    private static EntityEntry? RootOf(EntityEntry entry, EntryIndex index)
    {
        var current = entry;
        while (SavePlan.Of(current.Metadata).Ownership is { } ownership)
        {
            var part = current;
            var owner = index.Find(
                ownership,
                [.. ownership.Properties.Select(property => part.Property(property).CurrentValue)]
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
}
