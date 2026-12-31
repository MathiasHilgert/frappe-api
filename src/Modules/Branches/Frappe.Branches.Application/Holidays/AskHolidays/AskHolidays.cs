using Frappe.Platform.Application.Abstractions;
using Frappe.Platform.Application.Abstractions.Authorization;
using Frappe.Platform.Primitives;

namespace Frappe.Branches.Application.Holidays.AskHolidays;

/// <summary>
/// Asks a business what its branches do on the holidays that are near, reminds of the ones that are nearer, and marks
/// the days that were loaded for a holiday that moved. It changes no hours.
/// </summary>
/// <param name="AsOf">The tick that asked.</param>
[System]
internal sealed record AskHolidays(DateTimeOffset AsOf) : ICommand<Result>;
