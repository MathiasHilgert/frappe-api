using Frappe.Branches.Domain.Branches;
using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays.ListBranchHolidays;

/// <summary>The next holidays of the places of the branches, with what each branch does.</summary>
/// <param name="Until">The last day; a year from now when none is said.</param>
[Permission(BranchPermissions.View)]
internal sealed record ListBranchHolidays(DateOnly? Until) : IQuery<Result<BranchHolidaysResponse>>;
