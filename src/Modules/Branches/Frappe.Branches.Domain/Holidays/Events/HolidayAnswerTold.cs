using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Domain;

namespace Frappe.Branches.Domain.Holidays.Events;

/// <summary>
/// What a branch had answered of a holiday is told as it is put in service. It is not a new answer, so it is not
/// counted.
/// </summary>
internal sealed record HolidayAnswerTold(
    Holiday Holiday,
    BranchId BranchId,
    HolidayAnswer Answer,
    DateTimeOffset ToldAt
) : IDomainEvent;
