namespace Frappe.Platform.Application.Abstractions.Messaging;

/// <summary>
/// Sends an asynchronous command to the module that declares it, or a module-private message to this module.
/// The message is written to the outbox in the current unit of work and leaves only if that unit of work commits.
/// </summary>
public interface IMessageSender
{
    /// <summary>Sends an integration command or a module-private message.</summary>
    /// <param name="message">The message.</param>
    /// <param name="expiresIn">The deadline of an asynchronous command, measured from now.</param>
    /// <typeparam name="TMessage">An integration command or a module-private message.</typeparam>
    void Send<TMessage>(TMessage message, TimeSpan? expiresIn = null)
        where TMessage : class;
}
