using Frappe.Branches.Domain.Branches;

namespace Frappe.Branches.Domain.Holidays;

/// <summary>What a branch says of a holiday, or that it was asked and says nothing yet.</summary>
/// <param name="BranchId">The branch.</param>
/// <param name="Answer">What it does. None while nobody said it.</param>
/// <param name="AskedOn">The day it was asked. None for one that answered before.</param>
internal sealed record HolidayReply(BranchId BranchId, HolidayAnswer? Answer, DateOnly? AskedOn);
