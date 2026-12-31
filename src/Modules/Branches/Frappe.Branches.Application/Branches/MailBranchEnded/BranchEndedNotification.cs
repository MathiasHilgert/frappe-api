using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Branches.Application.Branches.MailBranchEnded;

/// <summary>
/// Tells an owner that the last day of a branch ended. Nobody did it then: whoever chose that day was told of when they
/// did.
/// </summary>
/// <param name="BranchId">The branch.</param>
/// <param name="PersonId">The owner who reads it.</param>
/// <param name="LastDay">The day that ended.</param>
/// <param name="ClosedAt">When it is closed for good since.</param>
[InternalMessage("notification.branch_ended")]
internal sealed record BranchEndedNotification(Guid BranchId, Guid PersonId, DateOnly LastDay, DateTimeOffset ClosedAt)
    : INotification;
