using Frappe.Platform.Application.Abstractions.Messaging;
using Frappe.Platform.Application.Abstractions.Notifications;

namespace Frappe.Branches.Application.Branches.MailLastDayTakenBack;

/// <summary>Tells an owner that a branch goes on after the day that was its last one.</summary>
/// <param name="BranchId">The branch.</param>
/// <param name="PersonId">The owner who reads it.</param>
/// <param name="ById">Who did it.</param>
/// <param name="LastDay">The day it was going to close.</param>
/// <param name="DecidedAt">When they did it. What was decided later has a mail of its own.</param>
[InternalMessage("notification.last_day_taken_back")]
internal sealed record LastDayTakenBackNotification(
    Guid BranchId,
    Guid PersonId,
    Guid ById,
    DateOnly LastDay,
    DateTimeOffset DecidedAt
) : INotification;
