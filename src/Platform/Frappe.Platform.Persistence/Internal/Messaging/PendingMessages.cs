using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Tenancy;
using Frappe.Platform.Messaging;

namespace Frappe.Platform.Persistence.Internal.Messaging;

/// <summary>The messages a handler sent in the current scope. The unit of work writes them to the outbox at flush.</summary>
internal sealed class PendingMessages(MessageCatalog catalog) : IMessageSender, IMessageScheduler
{
    private readonly List<Sent> _sent = [];

    public IReadOnlyList<Sent> Messages => _sent;

    public void Send<TMessage>(TMessage message, TimeSpan? expiresIn = null)
        where TMessage : class
    {
        ArgumentNullException.ThrowIfNull(message);
        var descriptor = catalog.Describe(message.GetType());
        if (descriptor.Kind == MessageKind.Event)
        {
            throw new InvalidOperationException(
                $"{descriptor.ClrType.Name} is an integration event: it is published by an IPublisher over a domain event, never sent."
            );
        }

        if (expiresIn is not null && descriptor.ExpiryEvent is null)
        {
            throw new InvalidOperationException(
                $"{descriptor.ClrType.Name} cannot carry a deadline: only an asynchronous command that declares its "
                    + "expiry event with [ExpiresWith] does."
            );
        }

        _sent.Add(new Sent(descriptor, message, expiresIn));
    }

    public void SendTo<TMessage>(TenantId tenant, TMessage message)
        where TMessage : class
    {
        if (tenant.Value == Guid.Empty)
            throw new ArgumentException("A tenant has an id.", nameof(tenant));

        Send(message);
        _sent[^1] = _sent[^1] with { Tenant = tenant };
    }

    public void Schedule(IInternalMessage message, DateTimeOffset deliverAt, string? subjectId = null)
    {
        ArgumentNullException.ThrowIfNull(message);
        _sent.Add(
            new Sent(catalog.Describe(message.GetType()), message, ExpiresIn: null)
            {
                DeliverAt = deliverAt,
                SubjectId = subjectId,
            }
        );
    }

    public void Clear() => _sent.Clear();

    internal sealed record Sent(MessageDescriptor Descriptor, object Message, TimeSpan? ExpiresIn)
    {
        public DateTimeOffset? DeliverAt { get; init; }

        public string? SubjectId { get; init; }

        /// <summary>The tenant it was sent to by name; <see langword="null"/> for the one of the work.</summary>
        public TenantId? Tenant { get; init; }
    }
}
