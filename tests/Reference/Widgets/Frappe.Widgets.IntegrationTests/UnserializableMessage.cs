using Frappe.Platform.Application.Abstractions.Messaging;

namespace Frappe.Widgets.IntegrationTests;

/// <summary>A message nothing can write to the outbox.</summary>
[InternalMessage("test.unserializable")]
internal sealed record UnserializableMessage : IInternalMessage
{
    public string Value => throw new NotSupportedException("This message cannot be serialized.");
}
