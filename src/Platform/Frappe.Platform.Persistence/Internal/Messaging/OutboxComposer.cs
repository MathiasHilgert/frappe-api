using System.Diagnostics;
using System.Globalization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Frappe.Platform.Messaging;
using Frappe.Platform.Triggers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>
/// Turns what a unit of work produced into outbox entries: the integration events its publishers map from the
/// pending domain events, and the messages its handlers sent. Runs after the changes are saved, so an aggregate's
/// version is already the one that will commit. A deleted aggregate is the exception: it is taken before the save,
/// and its events carry the version after the last committed one.
/// </summary>
internal sealed class OutboxComposer(MessageCatalog catalog, TimeProvider time)
{
    /// <summary>
    /// The aggregates that raised an event and are about to be deleted. The change tracker forgets them once they
    /// are saved, so they are taken before the save and handed to <see cref="Compose"/> after it. An aggregate
    /// added and removed in one unit of work is not among them: it never existed, and announces nothing.
    /// </summary>
    public static List<EntityEntry<IAggregateRoot>> Deleted(IReadOnlyList<ModuleDbContext> contexts) =>
        [
            .. contexts
                .SelectMany(context => context.ChangeTracker.Entries<IAggregateRoot>())
                .Where(aggregate => aggregate is { State: EntityState.Deleted, Entity.DomainEvents.Count: > 0 }),
        ];

    public List<OutboxEntry> Compose(
        IServiceProvider scope,
        IReadOnlyList<ModuleDbContext> contexts,
        IReadOnlyList<EntityEntry<IAggregateRoot>> deleted,
        TenantId? tenant
    )
    {
        var trigger = scope.GetRequiredService<ITriggerContext>();
        var pending = scope.GetRequiredService<PendingMessages>();
        var now = time.GetUtcNow();
        var correlation = trigger.CorrelationId
            ?? Activity.Current?.TraceId.ToHexString()
            ?? Guid.NewGuid().ToString("N");
        List<OutboxEntry> entries = [];

        MessageEnvelope Envelope(MessageDescriptor message, string module) =>
            new()
            {
                Id = Guid.CreateVersion7(now).ToString("D"),
                Source = $"{MessageDescriptor.SubjectPrefix}.{module}",
                Type = message.Subject,
                Time = now,
                // The contract decides: a global event never carries the tenant of whoever caused it.
                TenantId = message.IsGlobal
                    ? null
                    : tenant
                        ?? throw new InvalidOperationException(
                            $"{message.ClrType.Name} was produced by a unit of work that has no tenant. Every message belongs to a tenant unless its contract says it is global."
                        ),
                CorrelationId = correlation,
                CausationId = trigger.MessageId,
                TraceParent = Activity.Current?.Id,
                // Nor the language of whoever caused it: what a global subscriber writes is read by everyone.
                Locale = message.IsGlobal ? null : trigger.Locale,
            };

        foreach (var context in contexts)
        {
            foreach (var aggregate in context.ChangeTracker.Entries<IAggregateRoot>())
                entries.AddRange(Raised(scope, context, aggregate, aggregate.Entity.Version, Envelope));
        }

        // The deletion is the last change of an aggregate and no version is stored for it: its events carry the
        // one after the last stored, so a consumer that keeps the latest state never takes them for old.
        foreach (var aggregate in deleted)
        {
            var context = (ModuleDbContext)aggregate.Context;
            entries.AddRange(Raised(scope, context, aggregate, aggregate.Entity.Version + 1, Envelope));
        }

        foreach (var sent in pending.Messages)
        {
            // Its subscriber runs in no tenant: what a tenant put in it would end up outside.
            if (sent.Descriptor.IsGlobal && tenant is not null)
            {
                throw new InvalidOperationException(
                    $"{sent.Descriptor.ClrType.Name} is a global message and was sent by work of a tenant: only work of no tenant sends one."
                );
            }

            entries.Add(Sent(sent, trigger.ModuleName, now, Envelope));
        }

        return entries;
    }

    /// <summary>
    /// A global event reaches every module: only a row every business may read has something to tell them all. A
    /// global module-private message stays in its module, so a private row may send one; a tenant's never does.
    /// </summary>
    internal static void RefuseAGlobalMessageOfWhatIsNotShared(MessageDescriptor message, EntityEntry aggregate)
    {
        var access = aggregate.Metadata.GetGlobalAccess();
        var isAllowed =
            !message.IsGlobal
            || aggregate.Metadata.IsReadByEveryone()
            || (access == GlobalAccess.Private && message.Kind == MessageKind.Internal);
        if (!isAllowed)
        {
            var whose = access is null ? "belongs to a tenant" : "is private";
            throw new InvalidOperationException(
                $"{message.ClrType.Name} is a global message, and {aggregate.Metadata.ClrType.Name} {whose}: only an aggregate every business reads publishes a global event."
            );
        }
    }

    private static OutboxEntry Sent(
        PendingMessages.Sent sent,
        string? triggerModule,
        DateTimeOffset now,
        Func<MessageDescriptor, string, MessageEnvelope> envelope
    )
    {
        var module = triggerModule
            ?? throw new InvalidOperationException(
                $"{sent.Descriptor.ClrType.Name} was sent by a trigger that belongs to no module."
            );
        if (
            sent.Descriptor.Kind == MessageKind.Internal
            && !string.Equals(sent.Descriptor.Module, module, StringComparison.Ordinal)
        )
        {
            throw new InvalidOperationException(
                $"{sent.Descriptor.ClrType.Name} is private to the module '{sent.Descriptor.Module}' and cannot be sent from '{module}'."
            );
        }

        var stamped = envelope(sent.Descriptor, module) with
        {
            AggregateId = sent.SubjectId,
            ExpiresAt = sent.ExpiresIn is { } expiresIn ? now + expiresIn : null,
            DeliverAt = sent.DeliverAt,
        };
        return new(module, stamped, MessageJson.Serialize(sent.Message));
    }

    /// <summary>The aggregate's id as its column stores it.</summary>
    private static string? KeyOf(EntityEntry aggregate)
    {
        if (aggregate.Metadata.FindPrimaryKey() is not { Properties: [var key] })
            return null;

        var value = aggregate.Property(key.Name).CurrentValue;
        var stored = key.GetTypeMapping().Converter is { } converter ? converter.ConvertToProvider(value) : value;
        return Convert.ToString(stored, CultureInfo.InvariantCulture);
    }

    private IEnumerable<OutboxEntry> Raised(
        IServiceProvider scope,
        ModuleDbContext context,
        EntityEntry<IAggregateRoot> aggregate,
        long version,
        Func<MessageDescriptor, string, MessageEnvelope> envelope
    )
    {
        foreach (var domainEvent in aggregate.Entity.DomainEvents)
        {
            Activity.Current?.AddEvent(new ActivityEvent(domainEvent.GetType().Name));
            foreach (var publisher in catalog.PublishersOf(domainEvent.GetType()))
            {
                RefuseAGlobalMessageOfWhatIsNotShared(publisher.Message, aggregate);
                var stamped = envelope(publisher.Message, context.Schema) with
                {
                    AggregateId = KeyOf(aggregate),
                    AggregateVersion = version,
                };
                yield return new(context.Schema, stamped, MessageJson.Serialize(publisher.Map(scope, domainEvent)));
            }
        }
    }
}
