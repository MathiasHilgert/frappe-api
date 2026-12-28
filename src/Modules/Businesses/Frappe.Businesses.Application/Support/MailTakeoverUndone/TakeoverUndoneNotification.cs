using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Businesses.Application.Support.MailTakeoverUndone;

/// <summary>Tells somebody that support undid what was done with the account of the primary owner.</summary>
/// <param name="PersonId">Who reads it: that owner, somebody who is out, or whoever had the business meanwhile.</param>
/// <param name="OwnerId">Whose account it was.</param>
/// <param name="IsOut">Whether whoever reads it is not an owner any more.</param>
[InternalMessage("notification.takeover_undone")]
internal sealed record TakeoverUndoneNotification(Guid PersonId, Guid OwnerId, bool IsOut) : INotification;
