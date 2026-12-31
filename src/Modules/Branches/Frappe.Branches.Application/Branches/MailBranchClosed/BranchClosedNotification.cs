using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Branches.Application.Branches.MailBranchClosed;

/// <summary>Tells an owner that a branch was closed for good, or that it has a last day.</summary>
/// <param name="BranchId">The branch.</param>
/// <param name="PersonId">The owner who reads it.</param>
/// <param name="ById">Who did it.</param>
/// <param name="LastDay">The last day they chose; none when they closed it then.</param>
/// <param name="DecidedAt">When they did it. What was decided later has a mail of its own.</param>
[InternalMessage("notification.branch_closed")]
internal sealed record BranchClosedNotification(
    Guid BranchId,
    Guid PersonId,
    Guid ById,
    DateOnly? LastDay,
    DateTimeOffset DecidedAt
) : INotification;
