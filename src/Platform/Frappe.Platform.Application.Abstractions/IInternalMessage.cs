namespace Frappe.Platform.Application.Abstractions;

/// <summary>
/// A module-private message: it travels through the outbox and NATS but is consumed only by the module that
/// declares it, and never appears in Contracts.
/// </summary>
public interface IInternalMessage;
