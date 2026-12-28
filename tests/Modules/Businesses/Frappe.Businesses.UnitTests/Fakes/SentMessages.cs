using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Tenancy;

namespace Frappe.Businesses.UnitTests.Fakes;

/// <summary>What was sent to other modules, in order.</summary>
internal sealed class SentMessages : IMessageSender
{
    public List<object> All { get; } = [];

    public void Send<TMessage>(TMessage message, TimeSpan? expiresIn = null)
        where TMessage : class => All.Add(message);

    public void SendTo<TMessage>(TenantId tenant, TMessage message)
        where TMessage : class => throw new NotSupportedException();
}
