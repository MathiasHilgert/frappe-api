namespace Frappe.Branches.Domain.Holidays;

/// <summary>What a branch does on a holiday.</summary>
internal enum HolidayAnswer
{
    /// <summary>The hours of that day, also when they change later.</summary>
    AsUsual = 1,

    /// <summary>It does not open.</summary>
    Closed = 2,

    /// <summary>It opens at hours of its own.</summary>
    OtherHours = 4,
}
