using Frappe.Platform.Primitives;

namespace Frappe.Platform.Messaging;

/// <summary>
/// A thin trigger for one message type. It runs as the system principal in the message's tenant, or in none for a
/// global message, and dispatches to a command handler; a subscriber with nothing to do returns success.
/// </summary>
/// <typeparam name="T">An integration event, an asynchronous command or a module-private message.</typeparam>
public interface ISubscriber<T>
    where T : class
{
    ValueTask<Result> Handle(IncomingMessage<T> incoming, CancellationToken cancellationToken);
}
