using Frappe.Branches.Domain.Timetables;
using Frappe.Platform.Persistence;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Frappe.Branches.Infrastructure.Persistence.Schedules;

/// <summary>Keeps the hours of a branch in one column.</summary>
[JsonColumn]
internal sealed class HoursConverter()
    : ValueConverter<Hours, string>(hours => StoredHours.Write(hours), written => StoredHours.Read(written));
