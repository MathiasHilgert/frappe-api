using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Support.MailTakeoverUndone;

/// <summary>Tells somebody that support undid what was done with the account of an owner.</summary>
/// <param name="PersonId">Who reads it.</param>
/// <param name="OwnerId">Whose account it was.</param>
/// <param name="Reader">What whoever reads it has to do with it.</param>
[InternalMessage("notification.takeover_undone")]
internal sealed record TakeoverUndoneNotification(Guid PersonId, Guid OwnerId, TakeoverReader Reader) : INotification;
