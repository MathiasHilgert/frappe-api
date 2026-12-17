namespace Frappe.Platform.Application.Abstractions.Notifications;

/// <summary>
/// Something a person should hear about. It is a module-private message, so it leaves only if the change that
/// caused it commits, and it is retried and dead-lettered like any other. It carries ids: who is told and what is
/// said is read when it is sent, by its <see cref="INotificationComposer{T}"/>.
/// </summary>
public interface INotification : IInternalMessage;
