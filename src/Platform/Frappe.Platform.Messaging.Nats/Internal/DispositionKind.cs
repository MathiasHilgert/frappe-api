namespace Frappe.Platform.Messaging.Nats.Internal;

internal enum DispositionKind
{
    Ack = 0,
    Retry = 1,
    Terminate = 2,
}
