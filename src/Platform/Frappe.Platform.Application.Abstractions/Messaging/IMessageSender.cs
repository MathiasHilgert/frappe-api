using Frappe.Platform.Application.Abstractions.Tenancy;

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

    /// <summary>
    /// Sends one to a tenant from work of none: a global job reads what is due and tells each tenant, which does its own
    /// part in a unit of work of its own. Only the platform itself may name a tenant this way, outside of any, and never in work that
    /// a person started, however many messages ago.
    /// </summary>
    /// <param name="tenant">The tenant it is handled in.</param>
    /// <param name="message">The message. It is handled in the language of the tenant.</param>
    /// <typeparam name="TMessage">An integration command or a module-private message.</typeparam>
    void SendTo<TMessage>(TenantId tenant, TMessage message)
        where TMessage : class;
}
