using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Branches.Application.Branches.MailBranchMoved;

/// <summary>Tells an owner that a branch moved.</summary>
/// <param name="BranchId">The branch.</param>
/// <param name="PersonId">The owner who reads it.</param>
/// <param name="ById">Who did it.</param>
/// <param name="MovedAt">When.</param>
[InternalMessage("notification.branch_moved")]
internal sealed record BranchMovedNotification(Guid BranchId, Guid PersonId, Guid ById, DateTimeOffset MovedAt)
    : INotification;
