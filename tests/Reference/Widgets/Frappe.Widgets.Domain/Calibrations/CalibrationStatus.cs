namespace Frappe.Widgets.Domain.Calibrations;

/// <summary>The state of an attempt. An id with no record yet is pending.</summary>
internal enum CalibrationStatus
{
    Running = 0,
    Completed = 1,
    Rejected = 2,
    Cancelled = 3,
    Reverted = 4,
    Expired = 5,
}
