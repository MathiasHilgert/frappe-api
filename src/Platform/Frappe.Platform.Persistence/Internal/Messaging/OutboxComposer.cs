using System.Diagnostics;
using System.Globalization;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Domain;
using Frappe.Platform.Messaging;
using Frappe.Platform.Triggers;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.Extensions.DependencyInjection;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>
/// Turns what a unit of work produced into outbox entries: the integration events its publishers map from the
/// pending domain events, and the messages its handlers sent. Runs after the changes are saved, so an aggregate's
/// version is already the one that will commit.
/// </summary>
internal sealed class OutboxComposer(MessageCatalog catalog, TimeProvider time)
{
    public List<OutboxEntry> Compose(IServiceProvider scope, IReadOnlyList<ModuleDbContext> contexts, TenantId? tenant)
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
                TenantId = tenant
                    ?? throw new InvalidOperationException(
                        $"{message.ClrType.Name} was produced by a unit of work that has no tenant. Every message belongs to a tenant."
                    ),
                CorrelationId = correlation,
                CausationId = trigger.MessageId,
                TraceParent = Activity.Current?.Id,
                Locale = trigger.Locale,
            };

        foreach (var context in contexts)
        {
            foreach (var aggregate in context.ChangeTracker.Entries<IAggregateRoot>())
            {
                foreach (var domainEvent in aggregate.Entity.DomainEvents)
                {
                    Activity.Current?.AddEvent(new ActivityEvent(domainEvent.GetType().Name));
                    foreach (var publisher in catalog.PublishersOf(domainEvent.GetType()))
                    {
                        var envelope = Envelope(publisher.Message, context.Schema) with
                        {
                            AggregateId = KeyOf(aggregate),
                            AggregateVersion = aggregate.Entity.Version,
                        };
                        entries.Add(
                            new(context.Schema, envelope, MessageJson.Serialize(publisher.Map(scope, domainEvent)))
                        );
                    }
                }
            }
        }

        entries.AddRange(pending.Messages.Select(sent => Sent(sent, trigger.ModuleName, now, Envelope)));
        return entries;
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
}
