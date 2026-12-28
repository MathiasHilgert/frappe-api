using System.Diagnostics;
using System.Globalization;
using Frappe.Platform.Application.Abstractions.Authorization;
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
        var now = time.GetUtcNow();
        var correlation = trigger.CorrelationId
            ?? Activity.Current?.TraceId.ToHexString()
            ?? Guid.NewGuid().ToString("N");
        List<OutboxEntry> entries = [];

        MessageEnvelope Envelope(MessageDescriptor message, string module) => EnvelopeTo(named: null, message, module);

        MessageEnvelope EnvelopeTo(TenantId? named, MessageDescriptor message, string module) =>
            new()
            {
                Id = Guid.CreateVersion7(now).ToString("D"),
                Source = $"{MessageDescriptor.SubjectPrefix}.{module}",
                Type = message.Subject,
                Time = now,
                // The contract decides: a global event never carries the tenant of whoever caused it.
                TenantId = message.IsGlobal
                    ? null
                    : named
                        ?? tenant
                        ?? throw new InvalidOperationException(
                            $"{message.ClrType.Name} was produced by a unit of work that has no tenant. Every message belongs to a tenant unless its contract says it is global."
                        ),
                CorrelationId = correlation,
                CausationId = trigger.MessageId,
                TraceParent = Activity.Current?.Id,
                // Nor the language of whoever caused it: what a global subscriber writes is read by everyone, and a
                // tenant that is told something by the platform hears it in its own.
                Locale = message.IsGlobal || named is not null ? null : trigger.Locale,
                Initiator = trigger.Initiator,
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

        foreach (var sent in scope.GetRequiredService<PendingMessages>().Messages)
        {
            RefuseATenantItMayNotName(scope, sent, tenant);
            entries.Add(
                Sent(sent, trigger.ModuleName, now, (message, module) => EnvelopeTo(sent.Tenant, message, module))
            );
        }

        return entries;
    }

    /// <summary>
    /// A global message leaves whoever it is about: no aggregate of a tenant publishes one. One of a private row may:
    /// that something happened is not what the row holds. No publisher compiles that reads a personal type, and a
    /// domain event carries value objects, never their text, so that holds.
    /// </summary>
    internal static void RefuseAGlobalMessageOfATenant(MessageDescriptor message, EntityEntry aggregate)
    {
        if (message.IsGlobal && aggregate.Metadata.GetGlobalAccess() is null)
        {
            throw new InvalidOperationException(
                $"{message.ClrType.Name} is a global message, and {aggregate.Metadata.ClrType.Name} belongs to a tenant: only an aggregate of no tenant publishes one."
            );
        }
    }

    /// <summary>
    /// A message sent goes to the tenant of its work, or to the one it names. Naming one is entering it: whoever is in a
    /// tenant stays there, and nobody who came with a request chooses one here, since nothing would check that it is theirs.
    /// Only a schedule or whoever runs the platform does: a message may carry what a caller chose, however many messages
    /// ago, and one that came with no session leaves nobody to ask.
    /// </summary>
    private static void RefuseATenantItMayNotName(IServiceProvider scope, PendingMessages.Sent sent, TenantId? tenant)
    {
        var name = sent.Descriptor.ClrType.Name;

        // Its subscriber runs in no tenant: what a tenant put in it would end up outside.
        if (sent.Descriptor.IsGlobal && tenant is not null)
        {
            throw new InvalidOperationException(
                $"{name} is a global message and was sent by work of a tenant: only work of no tenant sends one."
            );
        }

        if (sent.Tenant is null)
            return;

        if (sent.Descriptor.IsGlobal)
        {
            throw new InvalidOperationException(
                $"{name} is a global message and was sent to a tenant: its subscriber runs in none."
            );
        }

        if (tenant is not null || scope.GetRequiredService<ICurrentPrincipal>().Kind != PrincipalKind.System)
        {
            throw new InvalidOperationException(
                $"{name} was sent to a tenant by name: only the platform itself does it, in work that belongs to no tenant, such as a global job."
            );
        }

        if (scope.GetRequiredService<ITriggerContext>().Trigger is not (TriggerKind.Job or TriggerKind.Operator))
        {
            throw new InvalidOperationException(
                $"{name} was sent to a tenant by name in work that a message or a request started: nothing says that the tenant is theirs. A job names it, and a route enters it with WorksInFoundTenant."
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
                RefuseAGlobalMessageOfATenant(publisher.Message, aggregate);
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
